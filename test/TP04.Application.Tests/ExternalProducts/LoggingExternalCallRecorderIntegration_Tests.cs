using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using TP04.IntegrationMetrics;
using TP04.Products;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Modularity;
using Volo.Abp.Uow;
using Xunit;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (HU-05): el registro de llamadas externas contra una base real (la clase
/// concreta EfCoreLoggingExternalCallRecorder_Tests usa SQLite en memoria).
///
/// Además de comprobar que la fila se guarda, verifica lo más importante del diseño:
/// si falla el guardado de la métrica, la operación que llamó al recorder (la
/// consulta del usuario) termina bien y guarda sus propios cambios.
/// </summary>
public abstract class LoggingExternalCallRecorderIntegration_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IRepository<ExternalApiCallLog, Guid> _callLogRepository;
    private readonly IRepository<Product, Guid> _productRepository;

    protected LoggingExternalCallRecorderIntegration_Tests()
    {
        _callLogRepository = GetRequiredService<IRepository<ExternalApiCallLog, Guid>>();
        _productRepository = GetRequiredService<IRepository<Product, Guid>>();
    }

    [Fact]
    public async Task RecordAsync_Should_Save_Call_Log_With_Record_Data_When_Called()
    {
        var record = NewRecord();

        await GetRequiredService<IExternalCallRecorder>().RecordAsync(record);

        var logs = await WithUnitOfWorkAsync(() => _callLogRepository.GetListAsync());
        var log = logs.ShouldHaveSingleItem();
        log.Operation.ShouldBe(record.Operation);
        log.Outcome.ShouldBe(record.Outcome);
        log.DurationMs.ShouldBe(record.DurationMs);
        log.OccurredAt.ShouldBe(record.OccurredAt);
    }

    [Fact]
    public async Task Calling_Operation_Should_Complete_And_Save_Its_Changes_When_Saving_Call_Log_Fails()
    {
        // 1) Ya existe un registro con este Id.
        var existingId = Guid.NewGuid();
        await WithUnitOfWorkAsync(() => _callLogRepository.InsertAsync(
            new ExternalApiCallLog(existingId, ExternalCallOperation.TextSearch, ExternalCallOutcome.Success, 50, DateTime.UtcNow),
            autoSave: true));

        // 2) Un recorder que va a intentar guardar con ese mismo Id: la base lo
        //    rechaza de verdad (clave primaria duplicada).
        var guidGenerator = Substitute.For<IGuidGenerator>();
        guidGenerator.Create().Returns(existingId);
        var failingRecorder = new LoggingExternalCallRecorder(
            GetRequiredService<ILogger<LoggingExternalCallRecorder>>(),
            _callLogRepository,
            guidGenerator,
            GetRequiredService<IUnitOfWorkManager>());

        // 3) La "operación del usuario": guarda un producto SIN autoSave (se guarda al
        //    completar su unidad de trabajo) y en el medio registra la llamada.
        //    Si el registro fallido quedara en esta unidad de trabajo, el
        //    CompleteAsync de WithUnitOfWorkAsync lanzaría la excepción.
        var productId = await WithUnitOfWorkAsync(async () =>
        {
            var product = await GetRequiredService<ProductManager>().CreateAsync("7790000040001", "Yerba", "Playadito");
            await _productRepository.InsertAsync(product);

            await failingRecorder.RecordAsync(NewRecord());

            return product.Id;
        });

        // 4) El producto quedó guardado y sigue habiendo un solo registro de métrica.
        var savedProduct = await WithUnitOfWorkAsync(() => _productRepository.FindAsync(productId));
        savedProduct.ShouldNotBeNull();

        var logs = await WithUnitOfWorkAsync(() => _callLogRepository.GetListAsync());
        logs.Count.ShouldBe(1);
        logs.Single().Id.ShouldBe(existingId);
    }

    private static ExternalCallRecord NewRecord()
    {
        return new ExternalCallRecord
        {
            Operation = ExternalCallOperation.BarcodeLookup,
            Outcome = ExternalCallOutcome.NotFound,
            DurationMs = 320,
            OccurredAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc)
        };
    }
}
