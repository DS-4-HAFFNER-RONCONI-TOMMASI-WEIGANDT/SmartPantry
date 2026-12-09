using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03): datos para crear o reemplazar las preferencias del usuario
    /// actual. No recibe UserId: el dueño lo decide el servidor (ICurrentUser).
    ///
    /// Aquí solo se limita la cantidad de ingredientes para cortar pedidos enormes.
    /// El resto de las reglas (catálogo de alérgenos, largo, comas y duplicados) las
    /// valida la entidad UserPreference, que es la dueña de la regla.
    /// </summary>
    public class UpdateUserPreferenceDto
    {
        [Required]
        public List<string> WatchedAllergens { get; set; } = new();

        [Required]
        [MaxLength(UserPreferenceConsts.MaxWatchedIngredients)]
        public List<string> WatchedIngredients { get; set; } = new();

        public bool ShowAlerts { get; set; } = true;
    }
}
