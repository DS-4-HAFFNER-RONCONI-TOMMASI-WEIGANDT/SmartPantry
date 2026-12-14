using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: métricas de la integración con Open Food Facts, solo para el administrador
/// (permiso TP04Permissions.IntegrationMetrics.Default).
///
/// Endpoint que genera ABP (convención de Auto API Controllers):
///   GET /api/app/integration-metrics/summary?From=...&amp;To=...   GetSummaryAsync
/// </summary>
public interface IIntegrationMetricsAppService : IApplicationService
{
    Task<IntegrationMetricsSummaryDto> GetSummaryAsync(GetIntegrationMetricsInput input);
}
