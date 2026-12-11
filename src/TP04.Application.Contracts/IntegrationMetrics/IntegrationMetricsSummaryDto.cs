using System;
using System.Collections.Generic;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: resumen de las llamadas al catálogo externo en un rango de fechas.
/// From y To son los valores realmente usados (con los valores por defecto ya
/// aplicados), para que la pantalla muestre qué rango se consultó.
/// </summary>
public class IntegrationMetricsSummaryDto
{
    public DateTime From { get; set; }

    public DateTime To { get; set; }

    /// <summary>Total de llamadas del rango, sumando todas las operaciones.</summary>
    public int TotalCalls { get; set; }

    /// <summary>Una entrada por operación, aunque no haya tenido llamadas.</summary>
    public List<IntegrationOperationMetricsDto> Operations { get; set; } = new();
}
