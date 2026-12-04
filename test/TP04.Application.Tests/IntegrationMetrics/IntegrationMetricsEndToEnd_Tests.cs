using System;
using System.Linq;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using Volo.Abp.Modularity;
using Xunit;

namespace TP04.IntegrationMetrics;

/// <summary>
/// HU-05: recorrido completo de una métrica, de punta a punta, contra una base real
/// (la clase concreta EfCoreIntegrationMetricsEndToEnd_Tests usa SQLite en memoria).
///
///   consulta por código → ExternalCatalogGateway (real, #36)
///                       → IExternalCallRecorder (real: LoggingExternalCallRecorder, #35)
///                       → tabla ExternalApiCallLogs
///                       → GetSummaryAsync cuenta esa llamada con el resultado correcto.
///
/// Lo único simulado es el cliente HTTP de Open Food Facts (sin Internet en las
/// pruebas); su implementación real vive en HttpApi.Host y no está en esta suite.
/// </summary>
public abstract class IntegrationMetricsEndToEnd_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private const string Barcode = "7790000050001";

    [Theory]
    [InlineData(ExternalCallOutcome.Success)]
    [InlineData(ExternalCallOutcome.NotFound)]
    [InlineData(ExternalCallOutcome.RateLimited)]
    [InlineData(ExternalCallOutcome.Unavailable)]
    public async Task GetSummaryAsync_Should_Count_Barcode_Lookup_With_Its_Outcome_When_Lookup_Goes_Through_Real_Gateway_And_Recorder(
        ExternalCallOutcome expectedOutcome)
    {
        var gateway = new ExternalCatalogGateway(
            CatalogClientThatEndsWith(expectedOutcome),
            GetRequiredService<IExternalCallRecorder>());

        // Una consulta, dentro de su propia unidad de trabajo, como un request de la API.
        await WithUnitOfWorkAsync(() => gateway.GetByBarcodeAsync(Barcode));

        var summary = await GetRequiredService<IIntegrationMetricsAppService>()
            .GetSummaryAsync(new GetIntegrationMetricsInput());

        // Se registró una sola vez y en la operación correcta.
        summary.TotalCalls.ShouldBe(1);
        var barcode = summary.Operations.Single(o => o.Operation == ExternalCallOperation.BarcodeLookup);
        barcode.TotalCalls.ShouldBe(1);
        barcode.AverageDurationMs.ShouldNotBeNull();
        barcode.AverageDurationMs.Value.ShouldBeGreaterThanOrEqualTo(0);

        // Y con el resultado correcto: 1 en el esperado, 0 en los demás.
        barcode.SuccessCount.ShouldBe(expectedOutcome == ExternalCallOutcome.Success ? 1 : 0);
        barcode.NotFoundCount.ShouldBe(expectedOutcome == ExternalCallOutcome.NotFound ? 1 : 0);
        barcode.RateLimitedCount.ShouldBe(expectedOutcome == ExternalCallOutcome.RateLimited ? 1 : 0);
        barcode.UnavailableCount.ShouldBe(expectedOutcome == ExternalCallOutcome.Unavailable ? 1 : 0);

        summary.Operations.Single(o => o.Operation == ExternalCallOperation.TextSearch).TotalCalls.ShouldBe(0);
    }

    /// <summary>
    /// Cliente de Open Food Facts simulado que responde como el proveedor real en
    /// cada caso: con datos, sin producto, con límite de solicitudes o caído.
    /// </summary>
    private static IExternalProductCatalogClient CatalogClientThatEndsWith(ExternalCallOutcome outcome)
    {
        var client = Substitute.For<IExternalProductCatalogClient>();

        switch (outcome)
        {
            case ExternalCallOutcome.Success:
                client.GetByBarcodeAsync(Barcode)
                    .Returns(new ExternalProductDto { Barcode = Barcode, Name = "Yerba", Brand = "Playadito" });
                break;
            case ExternalCallOutcome.NotFound:
                client.GetByBarcodeAsync(Barcode).Returns((ExternalProductDto?)null);
                break;
            case ExternalCallOutcome.RateLimited:
                client.GetByBarcodeAsync(Barcode)
                    .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));
                break;
            default:
                client.GetByBarcodeAsync(Barcode)
                    .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));
                break;
        }

        return client;
    }
}
