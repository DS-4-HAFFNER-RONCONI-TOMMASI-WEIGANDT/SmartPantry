using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using TP04.ExternalProducts;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Validation;
using Xunit;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: pruebas del resumen de métricas de integración contra una base real (la
/// clase concreta EfCoreIntegrationMetricsAppService_Tests usa SQLite en memoria).
///
/// Los registros se cargan directo con el repositorio, con fechas y duraciones
/// conocidas, para comparar contra totales y promedios calculados a mano.
///
/// Estas pruebas usan AlwaysAllowAuthorizationService: el permiso se prueba en
/// Security/IntegrationMetricsAuthorization_Tests.
/// </summary>
public abstract class IntegrationMetricsAppService_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private static readonly DateTime RangeFrom = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime RangeTo = new(2026, 11, 8, 0, 0, 0, DateTimeKind.Utc);

    private readonly IIntegrationMetricsAppService _metricsAppService;
    private readonly IRepository<ExternalApiCallLog, Guid> _callLogRepository;

    protected IntegrationMetricsAppService_Tests()
    {
        _metricsAppService = GetRequiredService<IIntegrationMetricsAppService>();
        _callLogRepository = GetRequiredService<IRepository<ExternalApiCallLog, Guid>>();
    }

    // ---------- Agregación ----------

    [Fact]
    public async Task GetSummaryAsync_Should_Return_Totals_By_Outcome_And_Average_When_Data_Is_Known()
    {
        await InsertLogsAsync(
            // Búsqueda por código: 5 llamadas, promedio (100+200+300+50+1000)/5 = 330.
            // La primera está justo en "desde": los extremos se incluyen.
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, 100, RangeFrom),
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, 200, RangeFrom.AddDays(1)),
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.NotFound, 300, RangeFrom.AddDays(2)),
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.RateLimited, 50, RangeFrom.AddDays(3)),
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Unavailable, 1000, RangeTo),
            // Búsqueda por texto: 2 llamadas, promedio (400+600)/2 = 500.
            NewLog(ExternalCallOperation.TextSearch, ExternalCallOutcome.Success, 400, RangeFrom.AddDays(4)),
            NewLog(ExternalCallOperation.TextSearch, ExternalCallOutcome.Unavailable, 600, RangeFrom.AddDays(5)));

        var summary = await _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = RangeFrom, To = RangeTo });

        summary.From.ShouldBe(RangeFrom);
        summary.To.ShouldBe(RangeTo);
        summary.TotalCalls.ShouldBe(7);

        var barcode = summary.Operations.Single(o => o.Operation == ExternalCallOperation.BarcodeLookup);
        barcode.TotalCalls.ShouldBe(5);
        barcode.SuccessCount.ShouldBe(2);
        barcode.NotFoundCount.ShouldBe(1);
        barcode.RateLimitedCount.ShouldBe(1);
        barcode.UnavailableCount.ShouldBe(1);
        barcode.AverageDurationMs.ShouldBe(330);

        var text = summary.Operations.Single(o => o.Operation == ExternalCallOperation.TextSearch);
        text.TotalCalls.ShouldBe(2);
        text.SuccessCount.ShouldBe(1);
        text.NotFoundCount.ShouldBe(0);
        text.RateLimitedCount.ShouldBe(0);
        text.UnavailableCount.ShouldBe(1);
        text.AverageDurationMs.ShouldBe(500);
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Ignore_Calls_Outside_Range_When_Range_Is_Given()
    {
        await InsertLogsAsync(
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, 100, RangeFrom.AddSeconds(-1)),
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, 200, RangeFrom.AddDays(3)),
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, 300, RangeTo.AddSeconds(1)));

        var summary = await _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = RangeFrom, To = RangeTo });

        summary.TotalCalls.ShouldBe(1);
        var barcode = summary.Operations.Single(o => o.Operation == ExternalCallOperation.BarcodeLookup);
        barcode.TotalCalls.ShouldBe(1);
        barcode.AverageDurationMs.ShouldBe(200);
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Use_Last_Seven_Days_When_Range_Is_Not_Given()
    {
        var now = DateTime.UtcNow;
        await InsertLogsAsync(
            NewLog(ExternalCallOperation.TextSearch, ExternalCallOutcome.Success, 100, now.AddDays(-2)),
            NewLog(ExternalCallOperation.TextSearch, ExternalCallOutcome.Success, 100, now.AddDays(-10)));

        var summary = await _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput());

        summary.TotalCalls.ShouldBe(1);
        (summary.To - summary.From).ShouldBe(TimeSpan.FromDays(IntegrationMetricsConsts.DefaultRangeDays));
        summary.To.ShouldBeGreaterThanOrEqualTo(now);
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Return_Zero_And_Null_Average_When_Operation_Has_No_Calls()
    {
        await InsertLogsAsync(
            NewLog(ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, 100, RangeFrom.AddDays(1)));

        var summary = await _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = RangeFrom, To = RangeTo });

        // Las dos operaciones aparecen siempre.
        summary.Operations.Count.ShouldBe(Enum.GetValues<ExternalCallOperation>().Length);

        var text = summary.Operations.Single(o => o.Operation == ExternalCallOperation.TextSearch);
        text.TotalCalls.ShouldBe(0);
        text.SuccessCount.ShouldBe(0);
        text.AverageDurationMs.ShouldBeNull();
    }

    // ---------- Rango inválido ----------

    [Fact]
    public async Task GetSummaryAsync_Should_Throw_AbpValidationException_When_From_Is_After_To()
    {
        await Should.ThrowAsync<AbpValidationException>(() =>
            _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = RangeTo, To = RangeFrom }));
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Throw_AbpValidationException_When_Range_Exceeds_Max_Days()
    {
        var from = RangeTo.AddDays(-(IntegrationMetricsConsts.MaxRangeDays + 1));

        await Should.ThrowAsync<AbpValidationException>(() =>
            _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = from, To = RangeTo }));
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Accept_Range_When_It_Is_Exactly_Max_Days()
    {
        // Límite: 90 días justos es válido.
        var from = RangeTo.AddDays(-IntegrationMetricsConsts.MaxRangeDays);

        var summary = await _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = from, To = RangeTo });

        summary.TotalCalls.ShouldBe(0);
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Throw_AbpValidationException_When_Only_From_Is_Older_Than_Max_Days()
    {
        // Sin "hasta" se toma ahora: un "desde" de hace 100 días supera el máximo.
        await Should.ThrowAsync<AbpValidationException>(() =>
            _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput { From = DateTime.UtcNow.AddDays(-100) }));
    }

    // ---------- Ayudantes ----------

    private Task InsertLogsAsync(params ExternalApiCallLog[] logs)
    {
        return WithUnitOfWorkAsync(() => _callLogRepository.InsertManyAsync(logs, autoSave: true));
    }

    private static ExternalApiCallLog NewLog(
        ExternalCallOperation operation,
        ExternalCallOutcome outcome,
        long durationMs,
        DateTime occurredAt)
    {
        return new ExternalApiCallLog(Guid.NewGuid(), operation, outcome, durationMs, occurredAt);
    }
}
