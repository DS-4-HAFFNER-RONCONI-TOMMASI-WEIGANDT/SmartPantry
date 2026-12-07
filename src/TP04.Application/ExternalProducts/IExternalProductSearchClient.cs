using System.Threading.Tasks;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-3, RF-06): búsqueda por texto en el catálogo externo.
///
/// Interfaz propia en Application: el AppService no sabe que del otro lado está
/// Search-a-licious de Open Food Facts. La implementación HTTP
/// (OpenFoodFactsSearchClient) vive en HttpApi.Host.
///
/// Contrato de fallas (igual que IExternalProductCatalogClient):
///   - límite de solicitudes (HTTP 429) → ExternalCatalogRateLimitException;
///   - timeout, error de red, 5xx o JSON inválido → ExternalCatalogUnavailableException.
/// </summary>
public interface IExternalProductSearchClient
{
    /// <param name="text">Texto ya recortado.</param>
    /// <param name="page">Número de página, empezando en 1.</param>
    /// <param name="pageSize">Resultados por página.</param>
    Task<ExternalProductSearchPage> SearchAsync(string text, int page, int pageSize);
}
