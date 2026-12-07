using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-3, RF-06): búsqueda paginada por texto en Open Food Facts.
///
/// Autoriza (cualquier usuario autenticado), coordina y arma el DTO:
///   - convierte SkipCount / MaxResultCount (lo que manda Angular) en número de página;
///   - traduce las fallas del proveedor a estados (nunca un error 500);
///   - normaliza los datos (vacío o inválido = null, RF-09);
///   - mide la llamada y la registra con IExternalCallRecorder (operación TextSearch, HU-05).
///
/// Decisión: la búsqueda NO se agregó a ExternalCatalogGateway para no cambiar su
/// constructor, que ya usa el Frente 2. Se reutilizan sus funciones de normalización.
/// </summary>
[Authorize]
public class ExternalProductSearchAppService : TP04AppService, IExternalProductSearchAppService
{
    private readonly IExternalProductSearchClient _searchClient;
    private readonly IExternalCallRecorder _callRecorder;

    public ExternalProductSearchAppService(
        IExternalProductSearchClient searchClient,
        IExternalCallRecorder callRecorder)
    {
        _searchClient = searchClient;
        _callRecorder = callRecorder;
    }

    public async Task<ExternalProductSearchResultDto> SearchAsync(ExternalProductTextSearchDto input)
    {
        var text = input.Text.Trim();

        // ABP ya valida el DTO (1 a 50); se acota igual por si se llama sin validación.
        var pageSize = Math.Clamp(input.MaxResultCount, 1, ExternalProductConsts.MaxSearchPageSize);

        // Ejemplo: SkipCount 20 y MaxResultCount 10 → página 3 (Search-a-licious empieza en 1).
        var page = Math.Max(input.SkipCount, 0) / pageSize + 1;

        var startedAt = DateTime.UtcNow;
        ExternalProductSearchResultDto result;

        try
        {
            var found = await _searchClient.SearchAsync(text, page, pageSize);
            result = MapPage(found);
        }
        catch (ExternalCatalogRateLimitException)
        {
            result = WithoutResults(ExternalProductLookupStatus.RateLimited);
        }
        catch (ExternalCatalogUnavailableException)
        {
            result = WithoutResults(ExternalProductLookupStatus.Unavailable);
        }

        await RecordSafelyAsync(result.Status, startedAt);

        return result;
    }

    private static ExternalProductSearchResultDto MapPage(ExternalProductSearchPage found)
    {
        // Un resultado sin código no se puede abrir en el detalle: se descarta.
        var items = (found.Items ?? new())
            .Where(item => !string.IsNullOrWhiteSpace(item.Barcode))
            .Select(item => new ExternalProductSummaryDto
            {
                Barcode = item.Barcode.Trim(),
                Name = ExternalCatalogGateway.NullIfBlank(item.Name),
                Brand = ExternalCatalogGateway.NullIfBlank(item.Brand),
                ImageUrl = ExternalCatalogGateway.NullIfBlank(item.ImageUrl),
                NutriScore = ExternalCatalogGateway.NormalizeNutriScore(item.NutriScore)
            })
            .ToList();

        if (items.Count == 0)
        {
            return WithoutResults(ExternalProductLookupStatus.NotFound);
        }

        return new ExternalProductSearchResultDto
        {
            Status = ExternalProductLookupStatus.Found,
            // El total nunca puede ser menor que lo que se está mostrando.
            TotalCount = Math.Max(found.TotalCount, items.Count),
            Items = items
        };
    }

    private static ExternalProductSearchResultDto WithoutResults(ExternalProductLookupStatus status)
    {
        return new ExternalProductSearchResultDto { Status = status, TotalCount = 0 };
    }

    /// <summary>Un fallo del registro de métricas nunca rompe la búsqueda del usuario.</summary>
    private async Task RecordSafelyAsync(ExternalProductLookupStatus status, DateTime startedAt)
    {
        try
        {
            await _callRecorder.RecordAsync(new ExternalCallRecord
            {
                Operation = ExternalCallOperation.TextSearch,
                Outcome = ExternalCatalogGateway.ToOutcome(status),
                DurationMs = (long)(DateTime.UtcNow - startedAt).TotalMilliseconds,
                OccurredAt = startedAt
            });
        }
        catch (Exception)
        {
            // Se pierde este registro y la búsqueda sigue normalmente.
        }
    }
}
