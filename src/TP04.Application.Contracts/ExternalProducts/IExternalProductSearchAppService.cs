using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3, RF-06): búsqueda paginada por texto en el catálogo externo.
    /// Endpoint generado por ABP: POST /api/app/external-product-search/search
    /// (el nombre "Search" no empieza con Get, así que ABP lo publica como POST).
    /// </summary>
    public interface IExternalProductSearchAppService : IApplicationService
    {
        Task<ExternalProductSearchResultDto> SearchAsync(ExternalProductTextSearchDto input);
    }
}
