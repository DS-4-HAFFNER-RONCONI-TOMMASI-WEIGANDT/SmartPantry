using TP04.ExternalProducts;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: métricas de UNA operación externa (búsqueda por código o por texto) en el
/// rango consultado: cantidad de llamadas por resultado y duración promedio.
/// </summary>
public class IntegrationOperationMetricsDto
{
    public ExternalCallOperation Operation { get; set; }

    public int TotalCalls { get; set; }

    public int SuccessCount { get; set; }

    public int NotFoundCount { get; set; }

    public int RateLimitedCount { get; set; }

    public int UnavailableCount { get; set; }

    /// <summary>
    /// Duración promedio en milisegundos. null si no hubo llamadas: no se inventa un 0.
    /// </summary>
    public double? AverageDurationMs { get; set; }
}
