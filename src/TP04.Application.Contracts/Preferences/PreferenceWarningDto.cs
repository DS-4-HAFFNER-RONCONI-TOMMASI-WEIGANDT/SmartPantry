using System.Collections.Generic;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12 / HU-04): advertencia por preferencias de un producto para el
    /// usuario actual. Se calcula al consultar, guardar, agregar y listar; no se guarda.
    ///
    /// Regla de negocio 1: es informativa, no un diagnóstico (la pantalla lo avisa).
    /// Regla de negocio 2: si faltan datos, Status es NotVerifiable; NoMatch significa
    /// "sin coincidencias en los datos disponibles", nunca "seguro".
    /// </summary>
    public class PreferenceWarningDto
    {
        public PreferenceCheckStatus Status { get; set; }

        /// <summary>Tags del AllergenCatalog encontrados ("en:milk"). Vacía si no hay coincidencias.</summary>
        public List<string> MatchedAllergens { get; set; } = new();

        /// <summary>Términos vigilados encontrados en los ingredientes, como los escribió el usuario.</summary>
        public List<string> MatchedIngredients { get; set; } = new();

        /// <summary>Preferencia del usuario: si es false, la pantalla no muestra la advertencia.</summary>
        public bool ShowAlerts { get; set; }
    }
}
