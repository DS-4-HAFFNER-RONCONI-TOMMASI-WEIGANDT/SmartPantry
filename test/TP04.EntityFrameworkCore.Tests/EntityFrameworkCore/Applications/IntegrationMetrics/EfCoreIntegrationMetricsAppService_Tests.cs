using TP04.EntityFrameworkCore;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: ejecuta las pruebas del resumen de métricas contra la base SQLite en
/// memoria de la suite ABP (aislada y nueva para cada prueba).
/// </summary>
public class EfCoreIntegrationMetricsAppService_Tests : IntegrationMetricsAppService_Tests<TP04EntityFrameworkCoreTestModule>
{
}
