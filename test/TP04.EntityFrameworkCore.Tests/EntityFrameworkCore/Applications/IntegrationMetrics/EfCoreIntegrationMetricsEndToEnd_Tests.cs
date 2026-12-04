using TP04.EntityFrameworkCore;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: ejecuta el recorrido completo de una métrica (gateway, recorder y resumen)
/// contra la base SQLite en memoria de la suite ABP (aislada y nueva para cada prueba).
/// </summary>
public class EfCoreIntegrationMetricsEndToEnd_Tests : IntegrationMetricsEndToEnd_Tests<TP04EntityFrameworkCoreTestModule>
{
}
