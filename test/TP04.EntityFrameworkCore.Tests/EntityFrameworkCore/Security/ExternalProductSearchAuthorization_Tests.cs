using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using Volo.Abp.Authorization;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// TP final (F1-3, RF-06): autorización real de ExternalProductSearchAppService
/// (SecurityTestModule). Un anónimo es rechazado y un usuario común puede buscar.
///
/// En las pruebas no hay HttpApi.Host, así que nadie registra el cliente de búsqueda
/// de Open Food Facts: se registra un mock en AfterAddApplication (sin Internet). Así ABP puede
/// crear el AppService y la prueba mide solo la autorización.
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class ExternalProductSearchAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    // Se crean antes que el constructor base, que es el que llama a AfterAddApplication.
    private readonly IExternalProductSearchClient _searchClient = Substitute.For<IExternalProductSearchClient>();

    private readonly IExternalProductSearchAppService _searchAppService;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public ExternalProductSearchAuthorization_Tests()
    {
        _searchAppService = GetRequiredService<IExternalProductSearchAppService>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddSingleton(_searchClient);
    }

    [Fact]
    public async Task SearchAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _searchAppService.SearchAsync(new ExternalProductTextSearchDto { Text = "nutella" }));
        }

        // Rechazado antes de llegar al proveedor.
        await _searchClient.DidNotReceiveWithAnyArgs().SearchAsync(default!, default, default);
    }

    [Fact]
    public async Task SearchAsync_Should_Return_Result_When_User_Is_Authenticated()
    {
        _searchClient.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult(new ExternalProductSearchPage()));

        using (_principalAccessor.Change(SecurityTestPrincipals.User()))
        {
            var result = await _searchAppService.SearchAsync(new ExternalProductTextSearchDto { Text = "nutella" });

            result.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
        }
    }
}
