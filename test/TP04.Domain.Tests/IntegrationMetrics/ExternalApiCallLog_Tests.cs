using System;
using Shouldly;
using TP04.ExternalProducts;
using Xunit;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: reglas de la entidad ExternalApiCallLog. Pruebas unitarias puras: no usan
/// base de datos ni contenedor de ABP.
/// </summary>
public class ExternalApiCallLog_Tests
{
    private static readonly DateTime OccurredAt = new(2026, 12, 1, 15, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void Constructor_Should_Assign_All_Data_When_Data_Is_Valid()
    {
        var id = Guid.NewGuid();

        var log = new ExternalApiCallLog(id, ExternalCallOperation.TextSearch, ExternalCallOutcome.RateLimited, 850, OccurredAt);

        log.Id.ShouldBe(id);
        log.Operation.ShouldBe(ExternalCallOperation.TextSearch);
        log.Outcome.ShouldBe(ExternalCallOutcome.RateLimited);
        log.DurationMs.ShouldBe(850);
        log.OccurredAt.ShouldBe(OccurredAt);
    }

    [Fact]
    public void Constructor_Should_Accept_Zero_Duration_When_Call_Was_Instant()
    {
        // Límite inferior válido: una falla inmediata puede medir 0 ms.
        var log = new ExternalApiCallLog(Guid.NewGuid(), ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Unavailable, 0, OccurredAt);

        log.DurationMs.ShouldBe(0);
    }

    [Fact]
    public void Constructor_Should_Throw_ArgumentException_When_Duration_Is_Negative()
    {
        Should.Throw<ArgumentException>(() =>
            new ExternalApiCallLog(Guid.NewGuid(), ExternalCallOperation.BarcodeLookup, ExternalCallOutcome.Success, -1, OccurredAt));
    }

    [Fact]
    public void Constructor_Should_Throw_ArgumentOutOfRangeException_When_Operation_Is_Undefined()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new ExternalApiCallLog(Guid.NewGuid(), (ExternalCallOperation)99, ExternalCallOutcome.Success, 100, OccurredAt));
    }

    [Fact]
    public void Constructor_Should_Throw_ArgumentOutOfRangeException_When_Outcome_Is_Undefined()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new ExternalApiCallLog(Guid.NewGuid(), ExternalCallOperation.BarcodeLookup, (ExternalCallOutcome)0, 100, OccurredAt));
    }
}
