using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using TP04.ExternalProducts;
using TP04.Permissions;
using Volo.Abp.Domain.Repositories;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: resumen de las llamadas al catálogo externo para el administrador.
///
/// Seguridad: solo con el permiso IntegrationMetrics.Default (el rol admin lo recibe
/// al correr DbMigrator). Los registros no tienen datos de usuarios (regla de
/// negocio 5), así que no hay nada que filtrar por propietario.
///
/// La validación del rango la hace GetIntegrationMetricsInput; acá solo se completan
/// los valores por defecto, se consulta y se arma el DTO.
/// </summary>
[Authorize(TP04Permissions.IntegrationMetrics.Default)]
public class IntegrationMetricsAppService : TP04AppService, IIntegrationMetricsAppService
{
    private readonly IRepository<ExternalApiCallLog, Guid> _callLogRepository;

    public IntegrationMetricsAppService(IRepository<ExternalApiCallLog, Guid> callLogRepository)
    {
        _callLogRepository = callLogRepository;
    }

    public virtual async Task<IntegrationMetricsSummaryDto> GetSummaryAsync(GetIntegrationMetricsInput input)
    {
        // 1) Rango: sin "hasta", ahora; sin "desde", los últimos 7 días. Ambos extremos
        //    se incluyen. UTC, igual que OccurredAt.
        var to = input.To ?? DateTime.UtcNow;
        var from = input.From ?? to.AddDays(-IntegrationMetricsConsts.DefaultRangeDays);

        // 2) Agregación en la base: GroupBy + Count/Sum/Average se traducen a un
        //    SELECT ... GROUP BY. Vuelve una fila por operación, nunca los registros.
        var query = (await _callLogRepository.GetQueryableAsync())
            .Where(l => l.OccurredAt >= from && l.OccurredAt <= to)
            .GroupBy(l => l.Operation)
            .Select(g => new
            {
                Operation = g.Key,
                TotalCalls = g.Count(),
                SuccessCount = g.Sum(l => l.Outcome == ExternalCallOutcome.Success ? 1 : 0),
                NotFoundCount = g.Sum(l => l.Outcome == ExternalCallOutcome.NotFound ? 1 : 0),
                RateLimitedCount = g.Sum(l => l.Outcome == ExternalCallOutcome.RateLimited ? 1 : 0),
                UnavailableCount = g.Sum(l => l.Outcome == ExternalCallOutcome.Unavailable ? 1 : 0),
                AverageDurationMs = g.Average(l => (double)l.DurationMs)
            });

        var rows = await AsyncExecuter.ToListAsync(query);

        // 3) Una entrada por cada operación, aunque no haya tenido llamadas, así la
        //    pantalla siempre muestra las dos. Sin llamadas, el promedio queda en null.
        var operations = Enum.GetValues<ExternalCallOperation>()
            .Select(operation =>
            {
                var row = rows.FirstOrDefault(r => r.Operation == operation);

                return row == null
                    ? new IntegrationOperationMetricsDto { Operation = operation }
                    : new IntegrationOperationMetricsDto
                    {
                        Operation = operation,
                        TotalCalls = row.TotalCalls,
                        SuccessCount = row.SuccessCount,
                        NotFoundCount = row.NotFoundCount,
                        RateLimitedCount = row.RateLimitedCount,
                        UnavailableCount = row.UnavailableCount,
                        AverageDurationMs = row.AverageDurationMs
                    };
            })
            .ToList();

        return new IntegrationMetricsSummaryDto
        {
            From = from,
            To = to,
            TotalCalls = operations.Sum(o => o.TotalCalls),
            Operations = operations
        };
    }
}
