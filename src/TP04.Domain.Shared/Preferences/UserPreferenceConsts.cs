namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03): límites de las preferencias alimentarias del usuario.
    /// Los usan la entidad, el mapeo de EF Core y los DTO, así la regla está en un
    /// solo lugar. La pantalla Angular repite las mismas reglas por usabilidad.
    /// </summary>
    public static class UserPreferenceConsts
    {
        /// <summary>Cantidad máxima de ingredientes (términos libres) a vigilar.</summary>
        public const int MaxWatchedIngredients = 20;

        /// <summary>Largo máximo de cada ingrediente vigilado ("aceite de palma").</summary>
        public const int MaxIngredientLength = 50;

        /// <summary>
        /// Largo de la columna de ingredientes: se guardan separados por coma, así que
        /// alcanza con 20 términos de 50 caracteres más sus separadores.
        /// </summary>
        public const int MaxWatchedIngredientsLength = MaxWatchedIngredients * (MaxIngredientLength + 1);

        /// <summary>
        /// Largo de la columna de alérgenos: los 14 tags del catálogo separados por coma
        /// ocupan unos 200 caracteres; el margen evita cambiar el esquema si se agrega alguno.
        /// </summary>
        public const int MaxWatchedAllergensLength = 1000;

        /// <summary>RF-02: largo máximo de la URL de la foto de perfil (opcional).</summary>
        public const int MaxProfilePhotoUrlLength = 500;
    }
}
