using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using TP04.Preferences;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// Consulta por código de barras en el catálogo externo (TP07 / RF-05).
    ///
    /// TP final (RF-07 / RF-09 / HU-05): ya no habla directo con el cliente HTTP. Usa
    /// <see cref="ExternalCatalogGateway"/>, que traduce las fallas a estados, normaliza
    /// los datos y registra cada llamada para las métricas (HU-05). Este AppService solo
    /// autoriza, coordina y arma el DTO de salida con los datos de RF-07 y la lista
    /// <c>MissingFields</c> de RF-09.
    ///
    /// TP final (RF-12 / HU-04): si el producto se encontró, agrega la advertencia por
    /// las preferencias del usuario actual, calculada con los datos del proveedor
    /// (<see cref="PreferenceWarningCalculator"/>).
    /// </summary>
    [Authorize]
    public class ExternalProductLookupAppService : TP04AppService, IExternalProductLookupAppService
    {
        private readonly ExternalCatalogGateway _catalogGateway;
        private readonly PreferenceWarningCalculator _preferenceWarningCalculator;

        public ExternalProductLookupAppService(
            ExternalCatalogGateway catalogGateway,
            PreferenceWarningCalculator preferenceWarningCalculator)
        {
            _catalogGateway = catalogGateway;
            _preferenceWarningCalculator = preferenceWarningCalculator;
        }

        public async Task<ExternalProductLookupResultDto> GetByBarcodeAsync(ExternalProductSearchDto input)
        {
            var barcode = input.Barcode.Trim();

            var lookup = await _catalogGateway.GetByBarcodeAsync(barcode);

            if (lookup.Product is null)
            {
                return WithoutProduct(barcode, lookup.Status);
            }

            var result = MapFound(lookup.Product);

            // RF-12: con los datos del proveedor, porque el producto todavía puede no estar guardado.
            result.PreferenceWarning = await _preferenceWarningCalculator.CalculateForCurrentUserAsync(
                lookup.Product.AllergenTags,
                lookup.Product.IngredientsText);

            return result;
        }

        private static ExternalProductLookupResultDto WithoutProduct(string barcode, ExternalProductLookupStatus status)
        {
            // Sin producto: todos los datos (y la advertencia) quedan en null y MissingFields
            // vacío, como documenta el contrato.
            return new ExternalProductLookupResultDto { Status = status, Barcode = barcode };
        }

        private static ExternalProductLookupResultDto MapFound(ExternalProductDto product)
        {
            // El gateway ya entrega los datos normalizados: vacío o inválido = null.
            var result = new ExternalProductLookupResultDto
            {
                Status = ExternalProductLookupStatus.Found,
                Barcode = product.Barcode,
                Name = product.Name,
                Brand = product.Brand,
                ImageUrl = product.ImageUrl,
                Categories = product.Categories,
                IngredientsText = product.IngredientsText,
                AllergenTags = product.AllergenTags,
                NutriScore = product.NutriScore,
                NovaGroup = product.NovaGroup
            };

            // RF-09: el campo queda en null y se informa su nombre; no se inventa ningún valor.
            // Una lista de alérgenos VACÍA (no null) sí está informada: "sin alérgenos detectados".
            if (result.Name is null) result.MissingFields.Add(ExternalProductLookupResultDto.NameField);
            if (result.Brand is null) result.MissingFields.Add(ExternalProductLookupResultDto.BrandField);
            if (result.ImageUrl is null) result.MissingFields.Add(ExternalProductLookupResultDto.ImageUrlField);
            if (result.Categories is null) result.MissingFields.Add(ExternalProductLookupResultDto.CategoriesField);
            if (result.IngredientsText is null) result.MissingFields.Add(ExternalProductLookupResultDto.IngredientsTextField);
            if (result.AllergenTags is null) result.MissingFields.Add(ExternalProductLookupResultDto.AllergenTagsField);
            if (result.NutriScore is null) result.MissingFields.Add(ExternalProductLookupResultDto.NutriScoreField);
            if (result.NovaGroup is null) result.MissingFields.Add(ExternalProductLookupResultDto.NovaGroupField);

            return result;
        }
    }
}
