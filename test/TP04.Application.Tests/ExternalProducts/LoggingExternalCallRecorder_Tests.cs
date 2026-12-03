using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using TP04.IntegrationMetrics;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Uow;
using Xunit;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (HU-05): pruebas unitarias del registro de llamadas externas.
/// Logger, repositorio y unidad de trabajo son mocks de NSubstitute; no se levanta
/// el módulo de la aplicación ni la base. El guardado real se prueba en
/// LoggingExternalCallRecorderIntegration_Tests.
/// </summary>
public class LoggingExternalCallRecorder_Tests
{
    private readonly ILogger<LoggingExternalCallRecorder> _logger;
    private readonly IRepository<ExternalApiCallLog, Guid> _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly LoggingExternalCallRecorder _recorder;

    public LoggingExternalCallRecorder_Tests()
    {
        _logger = Substitute.For<ILogger<LoggingExternalCallRecorder>>();
        _repository = Substitute.For<IRepository<ExternalApiCallLog, Guid>>();
        _unitOfWork = Substitute.For<IUnitOfWork>();

        var unitOfWorkManager = Substitute.For<IUnitOfWorkManager>();
        unitOfWorkManager
            .Begin(Arg.Any<AbpUnitOfWorkOptions>(), Arg.Any<bool>())
            .Returns(_unitOfWork);

        _recorder = new LoggingExternalCallRecorder(_logger, _repository, SimpleGuidGenerator.Instance, unitOfWorkManager);
    }

    [Fact]
    public async Task RecordAsync_Should_Write_Information_Log_When_Called()
    {
        await _recorder.RecordAsync(NewRecord());

        _logger.Received(1).Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Any<Arg.AnyType>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<Arg.AnyType, Exception?, string>>());
    }

    [Fact]
    public async Task RecordAsync_Should_Insert_Log_With_Record_Data_And_Complete_UnitOfWork_When_Called()
    {
        var record = NewRecord();

        await _recorder.RecordAsync(record);

        await _repository.Received(1).InsertAsync(
            Arg.Is<ExternalApiCallLog>(l =>
                l.Operation == record.Operation &&
                l.Outcome == record.Outcome &&
                l.DurationMs == record.DurationMs &&
                l.OccurredAt == record.OccurredAt),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_Should_Not_Throw_And_Write_Warning_When_Repository_Fails()
    {
        _repository
            .InsertAsync(Arg.Any<ExternalApiCallLog>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ExternalApiCallLog>(new InvalidOperationException("Falla simulada de la base")));

        await Should.NotThrowAsync(() => _recorder.RecordAsync(NewRecord()));

        _logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<Arg.AnyType>(),
            Arg.Any<InvalidOperationException>(),
            Arg.Any<Func<Arg.AnyType, Exception?, string>>());
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_Should_Not_Throw_When_Logger_Fails()
    {
        _logger
            .When(l => l.Log(
                Arg.Any<LogLevel>(),
                Arg.Any<EventId>(),
                Arg.Any<Arg.AnyType>(),
                Arg.Any<Exception?>(),
                Arg.Any<Func<Arg.AnyType, Exception?, string>>()))
            .Do(_ => throw new InvalidOperationException("Falla simulada del logger"));

        await Should.NotThrowAsync(() => _recorder.RecordAsync(NewRecord()));
    }

    private static ExternalCallRecord NewRecord()
    {
        return new ExternalCallRecord
        {
            Operation = ExternalCallOperation.BarcodeLookup,
            Outcome = ExternalCallOutcome.Success,
            DurationMs = 120,
            OccurredAt = new DateTime(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc)
        };
    }
}
