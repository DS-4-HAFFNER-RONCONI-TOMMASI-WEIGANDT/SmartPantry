using System.Collections.Generic;
using System.Threading.Tasks;
using Shouldly;
using TP04.Preferences;
using Volo.Abp.Authorization;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// TP final (RF-03): las preferencias son privadas. Con la autorización real
/// (SecurityTestModule) se comprueba que un anónimo es rechazado en las tres
/// operaciones y que un usuario común, sin permisos especiales, sí puede usarlas.
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class UserPreferenceAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    private readonly IUserPreferenceAppService _appService;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public UserPreferenceAuthorization_Tests()
    {
        _appService = GetRequiredService<IUserPreferenceAppService>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    [Fact]
    public async Task GetMineAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(() => _appService.GetMineAsync());
        }
    }

    [Fact]
    public async Task UpdateMineAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _appService.UpdateMineAsync(new UpdateUserPreferenceDto()));
        }
    }

    [Fact]
    public async Task GetAvailableAllergensAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(() => _appService.GetAvailableAllergensAsync());
        }
    }

    [Fact]
    public async Task UpdateMineAsync_Should_Save_And_Return_Own_Preferences_When_User_Is_Authenticated()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.User()))
        {
            await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:milk" }
            });

            (await _appService.GetMineAsync()).WatchedAllergens.ShouldBe(new[] { "en:milk" });
            (await _appService.GetAvailableAllergensAsync()).ShouldNotBeEmpty();
        }
    }
}
