using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Xunit;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-3, RF-06): pruebas unitarias de ExternalProductSearchAppService.
///
/// IExternalProductSearchClient e IExternalCallRecorder son mocks de NSubstitute:
/// no se usa OpenFoodFactsSearchClient, ni HttpClient, ni Internet. El AppService se
/// instancia directamente (modelo: ExternalProductLookupAppService_Tests).
/// </summary>
public class ExternalProductSearchAppService_Tests
{
    private readonly IExternalProductSearchClient _searchClient;
    private readonly IExternalCallRecorder _callRecorder;
    private readonly ExternalProductSearchAppService _appService;

    public ExternalProductSearchAppService_Tests()
    {
        _searchClient = Substitute.For<IExternalProductSearchClient>();
        _callRecorder = Substitute.For<IExternalCallRecorder>();
        _appService = new ExternalProductSearchAppService(_searchClient, _callRecorder);
    }

    // -------------------------------------------------------------------------
    // Con y sin resultados
    // -------------------------------------------------------------------------

    [Fact]
    public async Task SearchAsync_Should_Return_Found_With_Items_When_Provider_Has_Results()
    {
        ClientReturns(new ExternalProductSearchPage
        {
            TotalCount = 120,
            Items = new List<ExternalProductSummary>
            {
                new() { Barcode = "3017620422003", Name = "Nutella", Brand = "Ferrero", ImageUrl = "https://img/1.jpg", NutriScore = "e" },
                new() { Barcode = "7790580660000", Name = "Dulce de leche", Brand = null, ImageUrl = null, NutriScore = "unknown" }
            }
        });

        var result = await _appService.SearchAsync(Search("nutella"));

        result.Status.ShouldBe(ExternalProductLookupStatus.Found);
        result.TotalCount.ShouldBe(120);
        result.Items.Count.ShouldBe(2);
        result.Items[0].Barcode.ShouldBe("3017620422003");
        result.Items[0].Name.ShouldBe("Nutella");
        result.Items[0].Brand.ShouldBe("Ferrero");
        result.Items[0].ImageUrl.ShouldBe("https://img/1.jpg");
        result.Items[0].NutriScore.ShouldBe("e");

        // RF-09: lo que falta queda en null; un Nutri-Score inválido también.
        result.Items[1].Brand.ShouldBeNull();
        result.Items[1].ImageUrl.ShouldBeNull();
        result.Items[1].NutriScore.ShouldBeNull();
    }

    [Fact]
    public async Task SearchAsync_Should_Return_NotFound_When_Provider_Has_No_Results()
    {
        ClientReturns(new ExternalProductSearchPage { TotalCount = 0, Items = new List<ExternalProductSummary>() });

        var result = await _appService.SearchAsync(Search("zzzzzz"));

        result.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
        result.TotalCount.ShouldBe(0);
        result.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_Should_Discard_Items_Without_Barcode_When_Provider_Omits_It()
    {
        ClientReturns(new ExternalProductSearchPage
        {
            TotalCount = 2,
            Items = new List<ExternalProductSummary>
            {
                new() { Barcode = "  ", Name = "Sin código" },
                new() { Barcode = " 3017620422003 ", Name = "  Nutella  " }
            }
        });

        var result = await _appService.SearchAsync(Search("nutella"));

        result.Items.ShouldHaveSingleItem();
        result.Items[0].Barcode.ShouldBe("3017620422003");
        result.Items[0].Name.ShouldBe("Nutella");
    }

    [Fact]
    public async Task SearchAsync_Should_Trim_Text_When_Input_Has_Spaces()
    {
        ClientReturns(new ExternalProductSearchPage());

        await _appService.SearchAsync(Search("  galletitas  "));

        await _searchClient.Received(1).SearchAsync("galletitas", 1, 10);
    }

    // -------------------------------------------------------------------------
    // Fallas del proveedor
    // -------------------------------------------------------------------------

    [Fact]
    public async Task SearchAsync_Should_Return_RateLimited_When_Client_Reports_Rate_Limit()
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ExternalProductSearchPage>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));

        var result = await _appService.SearchAsync(Search("nutella"));

        result.Status.ShouldBe(ExternalProductLookupStatus.RateLimited);
        result.TotalCount.ShouldBe(0);
        result.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_Should_Return_Unavailable_When_Client_Reports_Provider_Unavailable()
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ExternalProductSearchPage>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));

        var result = await _appService.SearchAsync(Search("nutella"));

        result.Status.ShouldBe(ExternalProductLookupStatus.Unavailable);
        result.TotalCount.ShouldBe(0);
        result.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_Should_Not_Hide_Unexpected_Errors_When_Client_Fails_Unexpectedly()
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ExternalProductSearchPage>(new InvalidOperationException("Error inesperado")));

        await Should.ThrowAsync<InvalidOperationException>(() => _appService.SearchAsync(Search("nutella")));
    }

    // -------------------------------------------------------------------------
    // Cálculo de la página
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(0, 10, 1)]
    [InlineData(10, 10, 2)]
    [InlineData(20, 10, 3)]
    [InlineData(25, 10, 3)]
    [InlineData(50, 25, 3)]
    public async Task SearchAsync_Should_Request_Page_From_SkipCount_When_Paginating(int skipCount, int maxResultCount, int expectedPage)
    {
        ClientReturns(new ExternalProductSearchPage());

        await _appService.SearchAsync(new ExternalProductTextSearchDto
        {
            Text = "nutella",
            SkipCount = skipCount,
            MaxResultCount = maxResultCount
        });

        await _searchClient.Received(1).SearchAsync("nutella", expectedPage, maxResultCount);
    }

    [Fact]
    public async Task SearchAsync_Should_Limit_Page_Size_To_50_When_Called_Without_Validation()
    {
        ClientReturns(new ExternalProductSearchPage());

        await _appService.SearchAsync(new ExternalProductTextSearchDto { Text = "nutella", MaxResultCount = 500 });

        await _searchClient.Received(1).SearchAsync("nutella", 1, ExternalProductConsts.MaxSearchPageSize);
    }

    // -------------------------------------------------------------------------
    // Registro de la llamada (HU-05)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task SearchAsync_Should_Record_Success_When_Provider_Has_Results()
    {
        ClientReturns(new ExternalProductSearchPage
        {
            TotalCount = 1,
            Items = new List<ExternalProductSummary> { new() { Barcode = "3017620422003" } }
        });

        await _appService.SearchAsync(Search("nutella"));

        await ShouldRecordOnce(ExternalCallOutcome.Success);
    }

    [Fact]
    public async Task SearchAsync_Should_Record_NotFound_When_Provider_Has_No_Results()
    {
        ClientReturns(new ExternalProductSearchPage());

        await _appService.SearchAsync(Search("zzzzzz"));

        await ShouldRecordOnce(ExternalCallOutcome.NotFound);
    }

    [Fact]
    public async Task SearchAsync_Should_Record_RateLimited_When_Client_Reports_Rate_Limit()
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ExternalProductSearchPage>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));

        await _appService.SearchAsync(Search("nutella"));

        await ShouldRecordOnce(ExternalCallOutcome.RateLimited);
    }

    [Fact]
    public async Task SearchAsync_Should_Record_Unavailable_When_Client_Reports_Provider_Unavailable()
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromException<ExternalProductSearchPage>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));

        await _appService.SearchAsync(Search("nutella"));

        await ShouldRecordOnce(ExternalCallOutcome.Unavailable);
    }

    [Fact]
    public async Task SearchAsync_Should_Still_Respond_When_Recorder_Throws()
    {
        ClientReturns(new ExternalProductSearchPage());
        _callRecorder.RecordAsync(Arg.Any<ExternalCallRecord>())
            .Returns(Task.FromException(new InvalidOperationException("Falla simulada del registro")));

        var result = await _appService.SearchAsync(Search("nutella"));

        result.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
    }

    // -------------------------------------------------------------------------

    private void ClientReturns(ExternalProductSearchPage page)
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult(page));
    }

    private Task ShouldRecordOnce(ExternalCallOutcome outcome)
    {
        return _callRecorder.Received(1).RecordAsync(Arg.Is<ExternalCallRecord>(r =>
            r.Operation == ExternalCallOperation.TextSearch &&
            r.Outcome == outcome &&
            r.DurationMs >= 0));
    }

    private static ExternalProductTextSearchDto Search(string text)
    {
        return new ExternalProductTextSearchDto { Text = text };
    }
}
