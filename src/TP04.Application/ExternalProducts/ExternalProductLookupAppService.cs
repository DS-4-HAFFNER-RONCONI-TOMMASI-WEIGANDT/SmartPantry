using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// Consulta por código de barras en el catálogo externo (TP07 / RF-05).
    ///
    /// TP final (F1-1): ya no habla directo con el cliente HTTP. Usa
    /// <see cref="ExternalCatalogGateway"/>, que traduce las fallas a estados, normaliza
    /// los datos y registra cada llamada para las métricas (HU-05). Este AppService solo
    /// autoriza, coordina y arma el DTO de salida con los datos de RF-07 y la lista
    /// <c>MissingFields</c> de RF-09.
    /// </summary>
    [Authorize]
    public class ExternalProductLookupAppService : TP04AppService, IExternalProductLookupAppService
    {
        private readonly ExternalCatalogGateway _catalogGateway;

        public ExternalProductLookupAppService(ExternalCatalogGateway catalogGateway)
        {
            _catalogGateway = catalogGateway;
        }

        public async Task<ExternalProductLookupResultDto> GetByBarcodeAsync(ExternalProductSearchDto input)
        {
            var barcode = input.Barcode.Trim();

            var lookup = await _catalogGateway.GetByBarcodeAsync(barcode);

            return lookup.Product is null
                ? WithoutProduct(barcode, lookup.Status)
                : MapFound(lookup.Product);
        }

        private static ExternalProductLookupResultDto WithoutProduct(string barcode, ExternalProductLookupStatus status)
        {
            // Sin producto: todos los datos quedan en null y MissingFields vacío (como documenta el contrato).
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
