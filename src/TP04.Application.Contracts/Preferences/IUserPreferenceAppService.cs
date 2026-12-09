using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03 / HU-01): preferencias alimentarias del usuario autenticado.
    ///
    /// Todas las operaciones trabajan sobre el usuario actual (ICurrentUser). Ninguna
    /// recibe un Id, así que no hay forma de pedir las preferencias de otro usuario.
    ///
    /// Endpoints que genera ABP (convención de Auto API Controllers):
    ///   GET  /api/app/user-preference/mine                 GetMineAsync
    ///   PUT  /api/app/user-preference/mine                 UpdateMineAsync
    ///   GET  /api/app/user-preference/available-allergens  GetAvailableAllergensAsync
    ///   GET  /api/app/user-preference/my-photo             GetMyPhotoAsync
    ///   PUT  /api/app/user-preference/my-photo             UpdateMyPhotoAsync
    ///
    /// RF-02: la foto de perfil (URL) se guarda en la misma fila que las preferencias.
    /// El nombre visible y el correo se cambian en la pantalla de cuenta de ABP
    /// (/account/manage), que no se duplica.
    ///
    /// Ojo con los nombres: ABP quita del nombre el prefijo del verbo HTTP, y "GetAll"
    /// es uno de ellos. Un método "GetAllergen..." quedaría publicado como "ergen-...".
    /// </summary>
    public interface IUserPreferenceAppService : IApplicationService
    {
        /// <summary>Preferencias propias; si no tiene, los valores por defecto (sin crear nada).</summary>
        Task<UserPreferenceDto> GetMineAsync();

        /// <summary>Crea o reemplaza las preferencias propias.</summary>
        Task<UserPreferenceDto> UpdateMineAsync(UpdateUserPreferenceDto input);

        /// <summary>Los 14 tags de AllergenCatalog, para que la pantalla no repita la lista.</summary>
        Task<List<string>> GetAvailableAllergensAsync();

        /// <summary>RF-02: foto de perfil propia; PhotoUrl null si no tiene (sin crear nada).</summary>
        Task<ProfilePhotoDto> GetMyPhotoAsync();

        /// <summary>RF-02: cambia o quita (vacía) la foto propia. Crea la fila del usuario si no existía.</summary>
        Task<ProfilePhotoDto> UpdateMyPhotoAsync(UpdateProfilePhotoDto input);
    }
}
