namespace TP04.PantryItems
{
    /// <summary>
    /// Tipo de advertencia asociada a un ítem de despensa.
    ///
    /// Forma parte de la clave lógica de la advertencia: (PantryItemId, Type).
    /// Sólo existe Expiration (RF-15). Las advertencias por preferencias (RF-12) no
    /// son un PantryWarning: se calculan al consultar (PreferenceWarningDto en
    /// PantryItemDto) y no se guardan, porque cambian cuando el usuario edita sus
    /// preferencias.
    /// </summary>
    public enum PantryWarningType
    {
        Expiration = 1
    }
}
