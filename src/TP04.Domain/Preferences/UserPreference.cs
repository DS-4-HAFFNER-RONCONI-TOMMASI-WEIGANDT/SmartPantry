using System;
using System.Collections.Generic;
using System.Linq;
using TP04.Allergens;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03 / HU-01): preferencias alimentarias de un usuario. Qué
    /// alérgenos e ingredientes vigilar y si quiere ver alertas en pantalla. Son la
    /// base de las advertencias de RF-12.
    ///
    /// Regla de negocio 3: pertenecen a un único usuario. Hay una sola fila por
    /// usuario (índice único sobre OwnerId). El OwnerId lo decide el AppService con
    /// ICurrentUser, nunca el cliente, y no se puede cambiar.
    ///
    /// Las listas se guardan como texto separado por comas, igual que
    /// Product.AllergenTags. Por eso un ingrediente no puede contener comas. Para
    /// leerlas como lista se usan GetWatchedAllergens() y GetWatchedIngredients().
    /// </summary>
    public class UserPreference : AuditedAggregateRoot<Guid>
    {
        private const char ListSeparator = ',';

        /// <summary>Id del usuario dueño (AbpUsers.Id).</summary>
        public virtual Guid OwnerId { get; private set; }

        /// <summary>Tags del AllergenCatalog separados por coma ("en:milk,en:gluten"). "" = ninguno.</summary>
        public virtual string WatchedAllergens { get; private set; } = string.Empty;

        /// <summary>Términos libres separados por coma ("aceite de palma,maní"). "" = ninguno.</summary>
        public virtual string WatchedIngredients { get; private set; } = string.Empty;

        /// <summary>Si el usuario quiere ver las alertas en pantalla. Por defecto, sí.</summary>
        public virtual bool ShowAlerts { get; private set; }

        /// <summary>RF-02: URL de la foto de perfil, opcional. null = sin foto. Ver <see cref="SetProfilePhotoUrl"/>.</summary>
        public virtual string? ProfilePhotoUrl { get; private set; }

        // Requerido por EF Core.
        protected UserPreference() { }

        public UserPreference(Guid id, Guid ownerId) : base(id)
        {
            if (ownerId == Guid.Empty)
            {
                throw new ArgumentException("Las preferencias deben tener un propietario.", nameof(ownerId));
            }

            OwnerId = ownerId;
            ShowAlerts = true;
        }

        /// <summary>
        /// RF-03: reemplaza las preferencias. Primero valida y normaliza todo y recién
        /// después asigna: si algo es inválido, la entidad no queda modificada a medias.
        /// Una lista null se toma como vacía.
        /// </summary>
        public void Update(IEnumerable<string>? watchedAllergens, IEnumerable<string>? watchedIngredients, bool showAlerts)
        {
            var allergens = NormalizeAllergens(watchedAllergens);
            var ingredients = NormalizeIngredients(watchedIngredients);

            WatchedAllergens = string.Join(ListSeparator, allergens);
            WatchedIngredients = string.Join(ListSeparator, ingredients);
            ShowAlerts = showAlerts;
        }

        /// <summary>
        /// RF-02: cambia o quita la foto de perfil. Por decisión del grupo es una URL
        /// de imagen (no se suben archivos). Vacía o null = se quita la foto.
        ///
        /// Validar entradas (Desarrollo seguro): la URL se muestra como imagen, así que
        /// tiene que ser una dirección absoluta http o https; nunca otros esquemas
        /// (por ejemplo "javascript:") ni rutas relativas. Uri.TryCreate interpreta la
        /// dirección sin lanzar excepción y devuelve false si no es válida.
        /// </summary>
        public void SetProfilePhotoUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                ProfilePhotoUrl = null;
                return;
            }

            var trimmed = url.Trim();

            if (trimmed.Length > UserPreferenceConsts.MaxProfilePhotoUrlLength)
            {
                throw new BusinessException(TP04DomainErrorCodes.UserPreferenceProfilePhotoUrlTooLong)
                    .WithData("MaxLength", UserPreferenceConsts.MaxProfilePhotoUrlLength);
            }

            var isHttpUrl = Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

            if (!isHttpUrl)
            {
                throw new BusinessException(TP04DomainErrorCodes.UserPreferenceInvalidProfilePhotoUrl);
            }

            ProfilePhotoUrl = trimmed;
        }

        public List<string> GetWatchedAllergens()
        {
            return SplitList(WatchedAllergens);
        }

        public List<string> GetWatchedIngredients()
        {
            return SplitList(WatchedIngredients);
        }

        /// <summary>
        /// Alérgenos: ignora vacíos, exige que estén en el catálogo y devuelve cada uno
        /// una sola vez, en el orden del catálogo (así la lista guardada es estable).
        /// </summary>
        private static List<string> NormalizeAllergens(IEnumerable<string>? allergens)
        {
            var selected = new HashSet<string>();

            foreach (var allergen in allergens ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(allergen))
                {
                    continue;
                }

                if (!AllergenCatalog.IsKnown(allergen))
                {
                    throw new BusinessException(TP04DomainErrorCodes.UserPreferenceUnknownAllergen)
                        .WithData("Allergen", allergen.Trim());
                }

                selected.Add(allergen.Trim().ToLowerInvariant());
            }

            return AllergenCatalog.All.Where(selected.Contains).ToList();
        }

        /// <summary>
        /// Ingredientes: recorta, ignora vacíos, quita duplicados sin distinguir
        /// mayúsculas ni acentos (conserva la primera forma escrita) y controla los
        /// límites de UserPreferenceConsts. El máximo se cuenta sin los duplicados.
        /// </summary>
        private static List<string> NormalizeIngredients(IEnumerable<string>? ingredients)
        {
            var result = new List<string>();
            var seen = new HashSet<string>();

            foreach (var ingredient in ingredients ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(ingredient))
                {
                    continue;
                }

                var trimmed = ingredient.Trim();

                // La coma es el separador con el que se guarda la lista.
                if (trimmed.Contains(ListSeparator))
                {
                    throw new BusinessException(TP04DomainErrorCodes.UserPreferenceInvalidIngredient);
                }

                if (trimmed.Length > UserPreferenceConsts.MaxIngredientLength)
                {
                    throw new BusinessException(TP04DomainErrorCodes.UserPreferenceIngredientTooLong)
                        .WithData("MaxLength", UserPreferenceConsts.MaxIngredientLength);
                }

                if (seen.Add(PreferenceTextNormalizer.Normalize(trimmed)))
                {
                    result.Add(trimmed);
                }
            }

            if (result.Count > UserPreferenceConsts.MaxWatchedIngredients)
            {
                throw new BusinessException(TP04DomainErrorCodes.UserPreferenceTooManyIngredients)
                    .WithData("MaxCount", UserPreferenceConsts.MaxWatchedIngredients);
            }

            return result;
        }

        private static List<string> SplitList(string value)
        {
            return value.Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();
        }
    }
}
