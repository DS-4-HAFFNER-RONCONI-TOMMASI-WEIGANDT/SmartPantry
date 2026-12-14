namespace TP04.PantryItems
{
    /// <summary>
    /// RF-13: estado de vencimiento de un ítem de la despensa, para mostrarlo en pantalla.
    ///
    /// No se guarda: se calcula al consultar con la misma regla que el worker de
    /// vencimientos (RF-15), ver PantryItem.GetExpirationState.
    /// </summary>
    public enum PantryItemExpirationState
    {
        /// <summary>El ítem no tiene fecha de vencimiento (RF-09: no se inventa una).</summary>
        NoDate = 0,

        /// <summary>Sin aviso: vence después del umbral o el ítem ya fue consumido.</summary>
        Ok = 1,

        /// <summary>Vence hoy o dentro del umbral (el día límite está incluido).</summary>
        ExpiringSoon = 2,

        /// <summary>La fecha de vencimiento ya pasó.</summary>
        Expired = 3
    }
}
