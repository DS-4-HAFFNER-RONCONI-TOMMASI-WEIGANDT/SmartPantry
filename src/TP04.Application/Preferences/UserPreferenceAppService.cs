using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using TP04.Allergens;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03 / HU-01): preferencias alimentarias del usuario autenticado.
    /// RF-02: también la foto de perfil (URL), que vive en la misma entidad.
    ///
    /// Seguridad:
    ///  - [Authorize] en la clase: sin sesión ni token la API responde 401. No pide
    ///    permisos: cualquier usuario autenticado administra SUS preferencias.
    ///  - El dueño sale de ICurrentUser y ningún método recibe un Id, así que no se
    ///    pueden leer ni modificar las preferencias de otro usuario (regla de negocio 3).
    ///
    /// Coordina y mapea; las reglas (catálogo, límites, duplicados) están en la
    /// entidad UserPreference.
    /// </summary>
    [Authorize]
    public class UserPreferenceAppService : TP04AppService, IUserPreferenceAppService
    {
        private readonly IRepository<UserPreference, Guid> _userPreferenceRepository;

        public UserPreferenceAppService(IRepository<UserPreference, Guid> userPreferenceRepository)
        {
            _userPreferenceRepository = userPreferenceRepository;
        }

        public virtual async Task<UserPreferenceDto> GetMineAsync()
        {
            var ownerId = CurrentUser.GetId();
            var preference = await FindMineAsync(ownerId);

            // Sin preferencias guardadas: se devuelven los valores por defecto de la
            // entidad (ShowAlerts = true, listas vacías) sin insertarla. Así la regla
            // de los valores iniciales está en un solo lugar.
            return MapToDto(preference ?? new UserPreference(GuidGenerator.Create(), ownerId));
        }

        public virtual async Task<UserPreferenceDto> UpdateMineAsync(UpdateUserPreferenceDto input)
        {
            var ownerId = CurrentUser.GetId();
            var preference = await FindMineAsync(ownerId);

            if (preference == null)
            {
                // Primera vez: se crea la fila del usuario. El índice único sobre
                // OwnerId impide que queden dos filas para el mismo usuario.
                preference = new UserPreference(GuidGenerator.Create(), ownerId);
                preference.Update(input.WatchedAllergens, input.WatchedIngredients, input.ShowAlerts);
                await _userPreferenceRepository.InsertAsync(preference, autoSave: true);
            }
            else
            {
                // Si algún dato es inválido, la entidad lanza la excepción antes de
                // cambiar nada y la unidad de trabajo no persiste.
                preference.Update(input.WatchedAllergens, input.WatchedIngredients, input.ShowAlerts);
                await _userPreferenceRepository.UpdateAsync(preference, autoSave: true);
            }

            return MapToDto(preference);
        }

        public virtual Task<List<string>> GetAvailableAllergensAsync()
        {
            return Task.FromResult(AllergenCatalog.All.ToList());
        }

        public virtual async Task<ProfilePhotoDto> GetMyPhotoAsync()
        {
            var preference = await FindMineAsync(CurrentUser.GetId());

            return new ProfilePhotoDto { PhotoUrl = preference?.ProfilePhotoUrl };
        }

        public virtual async Task<ProfilePhotoDto> UpdateMyPhotoAsync(UpdateProfilePhotoDto input)
        {
            var ownerId = CurrentUser.GetId();
            var preference = await FindMineAsync(ownerId);

            if (preference == null)
            {
                // Igual que UpdateMineAsync: primera vez, se crea la fila del usuario con
                // las preferencias por defecto y la foto indicada.
                preference = new UserPreference(GuidGenerator.Create(), ownerId);
                preference.SetProfilePhotoUrl(input.PhotoUrl);
                await _userPreferenceRepository.InsertAsync(preference, autoSave: true);
            }
            else
            {
                // La entidad valida la URL antes de asignarla: si es inválida no cambia nada.
                preference.SetProfilePhotoUrl(input.PhotoUrl);
                await _userPreferenceRepository.UpdateAsync(preference, autoSave: true);
            }

            return new ProfilePhotoDto { PhotoUrl = preference.ProfilePhotoUrl };
        }

        private Task<UserPreference?> FindMineAsync(Guid ownerId)
        {
            return _userPreferenceRepository.FindAsync(p => p.OwnerId == ownerId);
        }

        private static UserPreferenceDto MapToDto(UserPreference preference)
        {
            return new UserPreferenceDto
            {
                WatchedAllergens = preference.GetWatchedAllergens(),
                WatchedIngredients = preference.GetWatchedIngredients(),
                ShowAlerts = preference.ShowAlerts
            };
        }
    }
}
