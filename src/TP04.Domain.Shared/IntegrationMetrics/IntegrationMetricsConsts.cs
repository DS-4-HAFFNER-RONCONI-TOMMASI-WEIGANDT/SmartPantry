namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: límites del resumen de métricas de la integración externa.
/// Los usan la validación del DTO y el AppService, así el valor está en un solo lugar.
/// </summary>
public static class IntegrationMetricsConsts
{
    /// <summary>Rango que se usa cuando no se indica "desde": los últimos 7 días.</summary>
    public const int DefaultRangeDays = 7;

    /// <summary>
    /// Rango máximo que se puede consultar. Acota el costo de la consulta de agregación.
    /// </summary>
    public const int MaxRangeDays = 90;
}
