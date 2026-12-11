using System.Collections.Generic;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using TP04.Products;
using Volo.Abp.Authorization;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// TP final (RF-08): autorización real de ProductAppService.SaveFromExternalAsync
/// (SecurityTestModule).
///
///  - Anónimo: rechazado, y ni siquiera se consulta al proveedor.
///  - Usuario común: puede guardar (el catálogo de productos es compartido).
///
/// El cliente de Open Food Facts es el mock registrado en TP04ApplicationTestModule.
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class ProductSaveFromExternalAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    private const string Barcode = "7790000031001";

    private readonly IProductAppService _productAppService;
    private readonly IExternalProductCatalogClient _catalogClient;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public ProductSaveFromExternalAuthorization_Tests()
    {
        _productAppService = GetRequiredService<IProductAppService>();
        _catalogClient = GetRequiredService<IExternalProductCatalogClient>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();

        _catalogClient.GetByBarcodeAsync(Barcode).Returns(Task.FromResult<ExternalProductDto?>(new ExternalProductDto
        {
            Barcode = Barcode,
            Name = "Galletitas de agua",
            Brand = "Marca G",
            IngredientsText = "Harina de trigo, agua, sal",
            AllergenTags = new List<string> { "en:gluten" }
        }));
    }

    [Fact]
    public async Task SaveFromExternalAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _productAppService.SaveFromExternalAsync(new SaveExternalProductDto { Barcode = Barcode }));
        }

        // La autorización se controla antes de consultar a Open Food Facts.
        await _catalogClient.Received(0).GetByBarcodeAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task SaveFromExternalAsync_Should_Succeed_When_User_Is_Authenticated()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.User()))
        {
            var result = await _productAppService.SaveFromExternalAsync(new SaveExternalProductDto { Barcode = Barcode });

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Product.ShouldNotBeNull();
            result.Product.Name.ShouldBe("Galletitas de agua");
        }
    }
}
