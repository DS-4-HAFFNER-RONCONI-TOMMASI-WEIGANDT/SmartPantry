namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12): resultado de comparar las preferencias del usuario con los
    /// datos de un producto. Una advertencia es informativa, no un diagnóstico
    /// (regla de negocio 1).
    ///
    /// Regla de negocio 2: si faltan los datos para verificar, el resultado es
    /// NotVerifiable. NoMatch significa "sin coincidencias en los datos disponibles",
    /// nunca "el producto es seguro".
    /// </summary>
    public enum PreferenceCheckStatus
    {
        /// <summary>El usuario no vigila alérgenos ni ingredientes.</summary>
        NoPreferences = 0,

        /// <summary>Sin coincidencias en los datos disponibles.</summary>
        NoMatch = 1,

        /// <summary>Algún alérgeno o ingrediente vigilado aparece en el producto.</summary>
        Match = 2,

        /// <summary>Sin coincidencias, pero faltan datos del producto para verificar.</summary>
        NotVerifiable = 3
    }
}
