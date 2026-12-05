using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Volo.Abp;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3, RF-06): implementación de <see cref="IExternalProductSearchClient"/>
    /// sobre Search-a-licious de Open Food Facts (POST /search con cuerpo JSON).
    ///
    /// Recibe el HttpClient por constructor: lo crea y configura IHttpClientFactory
    /// (URL base de búsqueda, tiempo máximo de espera y User-Agent) en
    /// TP04HttpApiHostModule. Nunca se instancia con new HttpClient().
    ///
    /// Mismo criterio de fallas que OpenFoodFactsProductCatalogClient:
    ///   200 → página de resultados
    ///   429 → ExternalCatalogRateLimitException
    ///   otros / timeout / error de red / JSON inválido → ExternalCatalogUnavailableException
    ///
    /// Forma de la respuesta (documentación y código de Search-a-licious): "hits" (lista
    /// de productos), "count" (total), "page" y "page_size". Los campos con idioma, como
    /// "product_name", llegan como texto en el idioma principal y además con sufijo
    /// ("product_name_es"). Los logs no incluyen el texto buscado (regla de negocio 5).
    /// Si el proveedor cambia su respuesta, la adaptación se hace solo en esta clase.
    /// </summary>
    public class OpenFoodFactsSearchClient : IExternalProductSearchClient
    {
        internal const string SearchPath = "search";

        /// <summary>Solo lo que muestra la lista de resultados.</summary>
        internal static readonly string[] SearchFields =
        {
            "code",
            "product_name",
            "product_name_es",
            "brands",
            "selected_images",
            "nutriscore_grade"
        };

        internal static readonly string[] SearchLangs = { "es", "en" };

        // Tamaños de imagen preferidos (de más liviano a más pesado) e idiomas preferidos.
        private static readonly string[] ImageSizes = { "small", "display", "thumb" };
        private static readonly string[] ImageLangs = { "es", "en" };

        // Las imágenes de Open Food Facts viven en esta carpeta; la dirección se arma con el
        // código de barras y el id de la imagen (documentación oficial "How to download images").
        private const string ImagesBaseUrl = "https://images.openfoodfacts.org/images/products";

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _httpClient;
        private readonly ILogger<OpenFoodFactsSearchClient> _logger;

        public OpenFoodFactsSearchClient(HttpClient httpClient, ILogger<OpenFoodFactsSearchClient> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<ExternalProductSearchPage> SearchAsync(string text, int page, int pageSize)
        {
            var request = new OpenFoodFactsSearchRequest
            {
                Q = Check.NotNullOrWhiteSpace(text, nameof(text)).Trim(),
                Page = page,
                PageSize = pageSize,
                Fields = SearchFields.ToList(),
                Langs = SearchLangs.ToList()
            };

            HttpResponseMessage response;

            try
            {
                response = await _httpClient.PostAsJsonAsync(SearchPath, request, JsonOptions);
            }
            catch (OperationCanceledException ex)
            {
                // HttpClient informa el tiempo de espera agotado como TaskCanceledException.
                _logger.LogWarning(ex, "Search-a-licious no respondió a tiempo.");
                throw new ExternalCatalogUnavailableException(
                    "La búsqueda de Open Food Facts no respondió dentro del tiempo máximo de espera.", ex);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Error de red al consultar Search-a-licious.");
                throw new ExternalCatalogUnavailableException(
                    "No se pudo establecer la comunicación con la búsqueda de Open Food Facts.", ex);
            }

            using (response)
            {
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    _logger.LogWarning("Search-a-licious limitó las solicitudes (HTTP 429).");
                    throw new ExternalCatalogRateLimitException(
                        "La búsqueda de Open Food Facts rechazó la consulta por límite de solicitudes (HTTP 429).");
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Search-a-licious respondió HTTP {StatusCode}.", (int)response.StatusCode);
                    throw new ExternalCatalogUnavailableException(
                        $"La búsqueda de Open Food Facts respondió HTTP {(int)response.StatusCode}.");
                }

                var body = await ReadBodyAsync(response);

                if (body?.Hits is null)
                {
                    // Sin "hits" la respuesta no sirve: se trata como proveedor no disponible.
                    _logger.LogWarning("Search-a-licious devolvió una respuesta sin 'hits'.");
                    throw new ExternalCatalogUnavailableException(
                        "La búsqueda de Open Food Facts devolvió una respuesta sin resultados interpretables.");
                }

                var items = body.Hits
                    .Where(hit => hit.ValueKind == JsonValueKind.Object)
                    .Select(MapHit)
                    .ToList();

                return new ExternalProductSearchPage
                {
                    TotalCount = body.Count ?? items.Count,
                    Items = items
                };
            }
        }

        private async Task<OpenFoodFactsSearchResponse?> ReadBodyAsync(HttpResponseMessage response)
        {
            try
            {
                return await response.Content.ReadFromJsonAsync<OpenFoodFactsSearchResponse>(JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Search-a-licious devolvió un JSON inválido.");
                throw new ExternalCatalogUnavailableException(
                    "La búsqueda de Open Food Facts devolvió una respuesta que no se puede interpretar.", ex);
            }
            catch (NotSupportedException ex)
            {
                // Content-Type distinto de JSON (por ejemplo, una página HTML de error).
                _logger.LogWarning(ex, "Search-a-licious devolvió un contenido no JSON.");
                throw new ExternalCatalogUnavailableException(
                    "La búsqueda de Open Food Facts devolvió una respuesta que no es JSON.", ex);
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex, "Se agotó el tiempo leyendo la respuesta de Search-a-licious.");
                throw new ExternalCatalogUnavailableException(
                    "La búsqueda de Open Food Facts no completó la respuesta dentro del tiempo máximo de espera.", ex);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Se cortó la respuesta de Search-a-licious.");
                throw new ExternalCatalogUnavailableException(
                    "Se interrumpió la respuesta de la búsqueda de Open Food Facts.", ex);
            }
        }

        /// <summary>Traduce un "hit" del proveedor a nuestro resumen. Lo que no esté → null.</summary>
        private static ExternalProductSummary MapHit(JsonElement hit)
        {
            var barcode = ReadText(hit, "code") ?? string.Empty;

            return new ExternalProductSummary
            {
                Barcode = barcode,
                Name = ReadText(hit, "product_name_es") ?? ReadText(hit, "product_name"),
                Brand = CleanBrand(ReadText(hit, "brands")),
                ImageUrl = ReadFrontImage(hit, barcode),
                NutriScore = ReadText(hit, "nutriscore_grade")
            };
        }

        /// <summary>
        /// Lee un campo como texto. Acepta texto, número (por ejemplo, un código) o una
        /// lista de textos (se unen con ", "). Vacío o ausente → null.
        /// </summary>
        private static string? ReadText(JsonElement hit, string name)
        {
            if (!hit.TryGetProperty(name, out var value))
            {
                return null;
            }

            string? text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                JsonValueKind.Array => string.Join(", ", value.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString())
                    .Where(item => !string.IsNullOrWhiteSpace(item))),
                _ => null
            };

            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }

        /// <summary>
        /// Imagen de frente. Search-a-licious puede entregar selected_images.front de dos formas:
        ///   1) un objeto {small|display|thumb: {idioma: url}} (como describe la documentación): se usa la URL;
        ///   2) una lista de {rev, imgid, sizes} SIN dirección (lo que devuelve hoy el servicio): la
        ///      dirección se arma con el código de barras y el imgid (imagen de 400 px).
        /// Si no hay nada utilizable, devuelve null (la pantalla muestra "Sin imagen").
        /// </summary>
        private static string? ReadFrontImage(JsonElement hit, string barcode)
        {
            if (!hit.TryGetProperty("selected_images", out var images)
                || images.ValueKind != JsonValueKind.Object
                || !images.TryGetProperty("front", out var front))
            {
                return null;
            }

            if (front.ValueKind == JsonValueKind.Object)
            {
                foreach (var size in ImageSizes)
                {
                    if (!front.TryGetProperty(size, out var byLanguage) || byLanguage.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    foreach (var lang in ImageLangs)
                    {
                        var url = ReadText(byLanguage, lang);
                        if (url is not null)
                        {
                            return url;
                        }
                    }

                    // Ningún idioma preferido: se usa el primero que haya.
                    var first = byLanguage.EnumerateObject()
                        .Select(property => property.Value)
                        .FirstOrDefault(v => v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()));

                    if (first.ValueKind == JsonValueKind.String)
                    {
                        return first.GetString()!.Trim();
                    }
                }

                return null;
            }

            if (front.ValueKind == JsonValueKind.Array)
            {
                foreach (var image in front.EnumerateArray())
                {
                    if (image.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var imageId = ReadText(image, "imgid");
                    if (imageId is not null && imageId.All(char.IsAsciiDigit))
                    {
                        return BuildImageUrl(barcode, imageId);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Dirección de una imagen subida (versión de 400 px): carpeta del producto + "{imgid}.400.jpg".
        /// Carpeta: con más de 8 dígitos, los 9 primeros en 3 grupos de 3 y el resto; si no, el código solo.
        /// </summary>
        private static string? BuildImageUrl(string barcode, string imageId)
        {
            if (barcode.Length == 0 || !barcode.All(char.IsAsciiDigit))
            {
                return null;
            }

            var folder = barcode.Length > 8
                ? $"{barcode[..3]}/{barcode[3..6]}/{barcode[6..9]}/{barcode[9..]}"
                : barcode;

            return $"{ImagesBaseUrl}/{folder}/{imageId}.400.jpg";
        }

        /// <summary>
        /// "brands" llega como etiquetas con prefijo de idioma (por ejemplo "xx:ferrero"): se quita el
        /// prefijo y se pone mayúscula inicial para mostrarlas ("Ferrero"). Vacío → null.
        /// </summary>
        private static string? CleanBrand(string? brands)
        {
            if (brands is null)
            {
                return null;
            }

            var parts = brands
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(brand => Regex.Replace(brand, "^[a-z]{2,3}:", string.Empty))
                .Where(brand => brand.Length > 0)
                .Select(brand => char.ToUpperInvariant(brand[0]) + brand[1..]);

            var joined = string.Join(", ", parts);
            return joined.Length == 0 ? null : joined;
        }
    }
}
