using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace TP04.PantryItems
{
    /// <summary>
    /// HU-04 / RF-15: advertencias de la despensa del usuario autenticado.
    ///
    /// Sólo lectura: las advertencias las crea y desactiva el worker de vencimientos
    /// (ExpirationWarningManager); acá no se crean ni se modifican.
    ///
    /// Endpoint que genera ABP (convención de Auto API Controllers):
    ///   GET /api/app/pantry-warning/my-active-list   GetMyActiveListAsync
    /// </summary>
    public interface IPantryWarningAppService : IApplicationService
    {
        Task<ListResultDto<PantryWarningDto>> GetMyActiveListAsync();
    }
}
