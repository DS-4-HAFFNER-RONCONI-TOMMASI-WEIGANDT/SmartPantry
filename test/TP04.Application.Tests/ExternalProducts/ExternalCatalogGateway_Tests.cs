using System;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Xunit;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-1, HU-05): pruebas unitarias de ExternalCatalogGateway.
///
/// Se comprueba que en CADA estado de la consulta se registra exactamente una llamada
/// con la operación y el resultado correctos, y que un fallo del registro nunca rompe
/// la consulta. El cliente HTTP y el registro son mocks de NSubstitute (sin Internet).
/// </summary>
public class ExternalCatalogGateway_Tests
{
    private const string Barcode = "3017620422003";

    private readonly IExternalProductCatalogClient _catalogClient;
    private readonly IExternalCallRecorder _callRecorder;
    private readonly ExternalCatalogGateway _gateway;

    public ExternalCatalogGateway_Tests()
    {
        _catalogClient = Substitute.For<IExternalProductCatalogClient>();
        _callRecorder = Substitute.For<IExternalCallRecorder>();
        _gateway = new ExternalCatalogGateway(_catalogClient, _callRecorder);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Record_Success_When_Product_Is_Found()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromResult<ExternalProductDto?>(new ExternalProductDto { Barcode = Barcode, Name = "Nutella" }));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Status.ShouldBe(ExternalProductLookupStatus.Found);
        lookup.Product.ShouldNotBeNull();
        await ShouldRecordOnce(ExternalCallOutcome.Success);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Record_NotFound_When_Client_Returns_Null()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromResult<ExternalProductDto?>(null));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
        lookup.Product.ShouldBeNull();
        await ShouldRecordOnce(ExternalCallOutcome.NotFound);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Record_RateLimited_When_Client_Reports_Rate_Limit()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Status.ShouldBe(ExternalProductLookupStatus.RateLimited);
        lookup.Product.ShouldBeNull();
        await ShouldRecordOnce(ExternalCallOutcome.RateLimited);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Record_Unavailable_When_Client_Reports_Provider_Unavailable()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Status.ShouldBe(ExternalProductLookupStatus.Unavailable);
        lookup.Product.ShouldBeNull();
        await ShouldRecordOnce(ExternalCallOutcome.Unavailable);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Record_Duration_And_Utc_Time_When_Called()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromResult<ExternalProductDto?>(null));
        var before = DateTime.UtcNow;

        await _gateway.GetByBarcodeAsync(Barcode);

        await _callRecorder.Received(1).RecordAsync(Arg.Is<ExternalCallRecord>(r =>
            r.DurationMs >= 0 &&
            r.OccurredAt.Kind == DateTimeKind.Utc &&
            r.OccurredAt >= before));
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Still_Respond_When_Recorder_Returns_Failed_Task()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromResult<ExternalProductDto?>(new ExternalProductDto { Barcode = Barcode }));
        _callRecorder.RecordAsync(Arg.Any<ExternalCallRecord>())
            .Returns(Task.FromException(new InvalidOperationException("Falla simulada del registro")));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Status.ShouldBe(ExternalProductLookupStatus.Found);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Still_Respond_When_Recorder_Throws_Immediately()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromResult<ExternalProductDto?>(null));
        _callRecorder
            .When(r => r.RecordAsync(Arg.Any<ExternalCallRecord>()))
            .Do(_ => throw new InvalidOperationException("Falla simulada del registro"));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Use_Requested_Barcode_When_Provider_Omits_It()
    {
        _catalogClient.GetByBarcodeAsync(Barcode)
            .Returns(Task.FromResult<ExternalProductDto?>(new ExternalProductDto { Barcode = "  " }));

        var lookup = await _gateway.GetByBarcodeAsync(Barcode);

        lookup.Product.ShouldNotBeNull();
        lookup.Product!.Barcode.ShouldBe(Barcode);
    }

    private Task ShouldRecordOnce(ExternalCallOutcome outcome)
    {
        return _callRecorder.Received(1).RecordAsync(Arg.Is<ExternalCallRecord>(r =>
            r.Operation == ExternalCallOperation.BarcodeLookup &&
            r.Outcome == outcome));
    }
}
