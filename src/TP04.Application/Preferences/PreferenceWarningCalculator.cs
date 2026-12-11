using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12 / HU-04): arma la advertencia por preferencias de un producto para
    /// el usuario actual. La usan la consulta externa, el guardado de productos y la
    /// despensa, así los tres calculan igual.
    ///
    /// No es un AppService (no se publica como endpoint): ABP la registra sola por ser
    /// ITransientDependency, igual que ExternalCatalogGateway. La regla de negocio está
    /// en <see cref="PreferenceWarningEvaluator"/> (dominio); acá solo se buscan las
    /// preferencias y se mapea el resultado a <see cref="PreferenceWarningDto"/>.
    ///
    /// Las advertencias se calculan cada vez y no se guardan.
    /// </summary>
    public class PreferenceWarningCalculator : ITransientDependency
    {
        private readonly IRepository<UserPreference, Guid> _userPreferenceRepository;
        private readonly ICurrentUser _currentUser;
        private readonly PreferenceWarningEvaluator _evaluator;

        public PreferenceWarningCalculator(
            IRepository<UserPreference, Guid> userPreferenceRepository,
            ICurrentUser currentUser,
            PreferenceWarningEvaluator evaluator)
        {
            _userPreferenceRepository = userPreferenceRepository;
            _currentUser = currentUser;
            _evaluator = evaluator;
        }

        /// <summary>
        /// Preferencias del usuario actual, con una sola consulta a la base. null si no
        /// guardó preferencias o si no hay usuario (no lanza excepción: sin usuario no
        /// hay nada que vigilar y el resultado es NoPreferences).
        /// </summary>
        public virtual async Task<UserPreference?> FindForCurrentUserAsync()
        {
            var ownerId = _currentUser.Id;

            if (ownerId is null)
            {
                return null;
            }

            // Regla de negocio 3: solo las preferencias del usuario actual.
            return await _userPreferenceRepository.FindAsync(p => p.OwnerId == ownerId.Value);
        }

        /// <summary>
        /// Advertencia de un producto con preferencias ya cargadas. No consulta la base:
        /// el listado de la despensa carga las preferencias una vez y llama a este método
        /// por cada ítem.
        ///
        /// Sin preferencias (null) las listas quedan vacías: el evaluador devuelve
        /// NoPreferences y ShowAlerts vale true, el valor por defecto de UserPreference.
        /// </summary>
        public virtual PreferenceWarningDto Calculate(
            UserPreference? preference,
            IEnumerable<string>? productAllergenTags,
            string? productIngredientsText)
        {
            var result = _evaluator.Evaluate(
                preference?.GetWatchedAllergens(),
                preference?.GetWatchedIngredients(),
                productAllergenTags,
                productIngredientsText);

            return new PreferenceWarningDto
            {
                Status = result.Status,
                MatchedAllergens = result.MatchedAllergens.ToList(),
                MatchedIngredients = result.MatchedIngredients.ToList(),
                ShowAlerts = preference?.ShowAlerts ?? true
            };
        }

        /// <summary>Busca las preferencias y calcula la advertencia de un solo producto.</summary>
        public virtual async Task<PreferenceWarningDto> CalculateForCurrentUserAsync(
            IEnumerable<string>? productAllergenTags,
            string? productIngredientsText)
        {
            var preference = await FindForCurrentUserAsync();
            return Calculate(preference, productAllergenTags, productIngredientsText);
        }
    }
}
