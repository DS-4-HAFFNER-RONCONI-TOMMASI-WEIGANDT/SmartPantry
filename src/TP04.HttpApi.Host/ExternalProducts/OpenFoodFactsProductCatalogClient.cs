using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Volo.Abp;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// Implementación de <see cref="IExternalProductCatalogClient"/> sobre Open Food Facts
    /// (Product Opener API v3).
    ///
    /// Recibe el HttpClient por constructor: lo crea y configura IHttpClientFactory
    /// (URL base, tiempo máximo de espera y User-Agent) en TP04HttpApiHostModule.
    /// Nunca se instancia con new HttpClient().
    ///
    /// Responsabilidades:
    ///   - Armar la ruta de API v3 con los campos necesarios.
    ///   - Interpretar los códigos HTTP del proveedor:
    ///       200 -> producto (null si la respuesta no trae producto)
    ///       404 -> null (no existe)
    ///       429 -> ExternalCatalogRateLimitException
    ///       otros / timeout / error de red / JSON inválido -> ExternalCatalogUnavailableException
    ///   - Traducir el JSON externo al DTO interno ExternalProductDto.
    /// Si el proveedor cambia su respuesta, la adaptación se hace solo en esta clase.
    ///
    /// TP final (F1-1, RF-07): se piden y traducen también categorías, ingredientes,
    /// alérgenos, Nutri-Score y NOVA. Esta clase solo traduce el formato del proveedor
    /// (texto con comas → lista, ingredientes en español primero, NOVA como número);
    /// la validación de valores (Nutri-Score a-e, NOVA 1-4, criterio de alérgenos) la
    /// hace ExternalCatalogGateway en Application, donde se prueba con mocks.
    /// </summary>
    public class OpenFoodFactsProductCatalogClient : IExternalProductCatalogClient
    {
        internal const string ProductPath = "api/v3/product/";

        // Nombres de campos de Product Opener API v3 (documentación oficial de Open Food Facts).
        internal const string ProductFields =
            "code,product_name,product_name_es,brands,image_front_url,image_url," +
            "categories,ingredients_text,ingredients_text_es,allergens_tags,nutriscore_grade,nova_group";

        private const string FailureStatus = "failure";

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _httpClient;
        private readonly ILogger<OpenFoodFactsProductCatalogClient> _logger;

        public OpenFoodFactsProductCatalogClient(
            HttpClient httpClient,
            ILogger<OpenFoodFactsProductCatalogClient> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<ExternalProductDto?> GetByBarcodeAsync(string barcode)
        {
            var code = Check.NotNullOrWhiteSpace(barcode, nameof(barcode)).Trim();
            var requestUri = $"{ProductPath}{Uri.EscapeDataString(code)}?fields={ProductFields}";

            HttpResponseMessage response;

            try
            {
                // Se usa el modo por defecto (ResponseContentRead) para que el tiempo máximo
                // de espera configurado cubra también la lectura completa del cuerpo.
                response = await _httpClient.GetAsync(requestUri);
            }
            catch (OperationCanceledException ex)
            {
                // HttpClient informa el tiempo de espera agotado como TaskCanceledException.
                _logger.LogWarning(ex, "Open Food Facts no respondió a tiempo para el código {Barcode}.", code);
                throw new ExternalCatalogUnavailableException(
                    "Open Food Facts no respondió dentro del tiempo máximo de espera.", ex);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Error de red al consultar Open Food Facts para el código {Barcode}.", code);
                throw new ExternalCatalogUnavailableException(
                    "No se pudo establecer la comunicación con Open Food Facts.", ex);
            }

            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    _logger.LogWarning("Open Food Facts limitó las solicitudes (HTTP 429) para el código {Barcode}.", code);
                    throw new ExternalCatalogRateLimitException(
                        "Open Food Facts rechazó la consulta por límite de solicitudes (HTTP 429).");
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "Open Food Facts respondió HTTP {StatusCode} para el código {Barcode}.",
                        (int)response.StatusCode,
                        code);
                    throw new ExternalCatalogUnavailableException(
                        $"Open Food Facts respondió HTTP {(int)response.StatusCode}.");
                }

                var body = await ReadBodyAsync(response, code);

                if (body?.Product == null
                    || string.Equals(body.Status, FailureStatus, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                return MapToExternalProduct(code, body);
            }
        }

        private async Task<OpenFoodFactsProductResponse?> ReadBodyAsync(HttpResponseMessage response, string code)
        {
            try
            {
                return await response.Content.ReadFromJsonAsync<OpenFoodFactsProductResponse>(JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Open Food Facts devolvió un JSON inválido para el código {Barcode}.", code);
                throw new ExternalCatalogUnavailableException(
                    "Open Food Facts devolvió una respuesta que no se puede interpretar.", ex);
            }
            catch (NotSupportedException ex)
            {
                // Content-Type distinto de JSON (por ejemplo, una página HTML de error).
                _logger.LogWarning(ex, "Open Food Facts devolvió un contenido no JSON para el código {Barcode}.", code);
                throw new ExternalCatalogUnavailableException(
                    "Open Food Facts devolvió una respuesta que no es JSON.", ex);
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex, "Se agotó el tiempo leyendo la respuesta de Open Food Facts para el código {Barcode}.", code);
                throw new ExternalCatalogUnavailableException(
                    "Open Food Facts no completó la respuesta dentro del tiempo máximo de espera.", ex);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Se cortó la respuesta de Open Food Facts para el código {Barcode}.", code);
                throw new ExternalCatalogUnavailableException(
                    "Se interrumpió la respuesta de Open Food Facts.", ex);
            }
        }

        private static ExternalProductDto MapToExternalProduct(string requestedCode, OpenFoodFactsProductResponse body)
        {
            var product = body.Product!;

            return new ExternalProductDto
            {
                Barcode = FirstNonBlank(body.Code) ?? requestedCode,
                Name = FirstNonBlank(product.ProductNameEs, product.ProductName),
                Brand = FirstNonBlank(product.Brands),
                ImageUrl = FirstNonBlank(product.ImageFrontUrl, product.ImageUrl),
                Categories = ReadCategories(product.Categories),
                // Se prefiere el texto en español; si no hay, el genérico.
                IngredientsText = FirstNonBlank(product.IngredientsTextEs, product.IngredientsText),
                // Tal como vienen ("en:milk"); el criterio de lista vacía lo aplica el gateway.
                AllergenTags = product.AllergensTags,
                NutriScore = FirstNonBlank(product.NutriscoreGrade),
                NovaGroup = ReadInteger(product.NovaGroup)
            };
        }

        /// <summary>
        /// Categorías como lista legible: separa el texto por comas y recorta cada parte.
        /// Si el proveedor mandara una lista, se usa tal cual. Sin categorías → null.
        /// </summary>
        private static List<string>? ReadCategories(JsonElement? value)
        {
            if (value is not { } element)
            {
                return null;
            }

            List<string> categories;

            if (element.ValueKind == JsonValueKind.String)
            {
                categories = (element.GetString() ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                categories = element.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString())
                    .Where(item => !string.IsNullOrWhiteSpace(item))
                    .Select(item => item!.Trim())
                    .ToList();
            }
            else
            {
                return null;
            }

            return categories.Count > 0 ? categories : null;
        }

        /// <summary>
        /// Lee un número entero que puede venir como número (4) o como texto ("4").
        /// Cualquier otra cosa (vacío, "unknown", decimales) → null. No se valida el rango acá.
        /// </summary>
        private static int? ReadInteger(JsonElement? value)
        {
            if (value is not { } element)
            {
                return null;
            }

            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
            {
                return number;
            }

            if (element.ValueKind == JsonValueKind.String
                && int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }

            return null;
        }

        private static string? FirstNonBlank(params string?[] values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return null;
        }
    }
}
