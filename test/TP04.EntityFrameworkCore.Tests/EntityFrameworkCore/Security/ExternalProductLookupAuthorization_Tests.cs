using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using Volo.Abp.Authorization;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// RF-05: autorización real de ExternalProductLookupAppService (SecurityTestModule).
/// Un anónimo es rechazado y un usuario común puede consultar por código de barras.
///
/// El cliente de Open Food Facts es el mock registrado en TP04ApplicationTestModule.
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class ExternalProductLookupAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    private const string Barcode = "7790000031002";

    private readonly IExternalProductLookupAppService _lookupAppService;
    private readonly IExternalProductCatalogClient _catalogClient;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public ExternalProductLookupAuthorization_Tests()
    {
        _lookupAppService = GetRequiredService<IExternalProductLookupAppService>();
        _catalogClient = GetRequiredService<IExternalProductCatalogClient>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();

        _catalogClient.GetByBarcodeAsync(Barcode).Returns(Task.FromResult<ExternalProductDto?>(
            new ExternalProductDto { Barcode = Barcode, Name = "Galletitas de agua" }));
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = Barcode }));
        }

        // Rechazado antes de llegar al proveedor.
        await _catalogClient.DidNotReceive().GetByBarcodeAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task GetByBarcodeAsync_Should_Return_Product_When_User_Is_Authenticated()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.User()))
        {
            var result = await _lookupAppService.GetByBarcodeAsync(
                new ExternalProductSearchDto { Barcode = Barcode });

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Name.ShouldBe("Galletitas de agua");
        }
    }
}
