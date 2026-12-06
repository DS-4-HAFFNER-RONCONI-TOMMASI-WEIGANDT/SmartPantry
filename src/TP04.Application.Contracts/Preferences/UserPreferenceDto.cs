using System.Collections.Generic;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03): preferencias alimentarias del usuario actual. No lleva Id ni
    /// OwnerId: siempre son las del usuario autenticado.
    /// </summary>
    public class UserPreferenceDto
    {
        /// <summary>Tags del AllergenCatalog ("en:milk"), en el orden del catálogo.</summary>
        public List<string> WatchedAllergens { get; set; } = new();

        /// <summary>Términos libres a vigilar ("aceite de palma").</summary>
        public List<string> WatchedIngredients { get; set; } = new();

        /// <summary>Si se muestran las alertas en pantalla. Por defecto, true.</summary>
        public bool ShowAlerts { get; set; }
    }
}
