using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// RF-04: autorización real de la lista de usuarios de Identity (SecurityTestModule).
///
///  - Anónimo y usuario común: rechazados; administrar usuarios es solo del administrador.
///  - Admin con el permiso de usuarios de Identity: obtiene la lista.
///
/// El código es de ABP; acá se comprueba que, con la configuración de la aplicación,
/// un usuario común no accede. La suite normal no lo prueba porque autoriza todo.
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class IdentityUserAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    private readonly IIdentityUserAppService _userAppService;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public IdentityUserAuthorization_Tests()
    {
        _userAppService = GetRequiredService<IIdentityUserAppService>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    [Fact]
    public async Task GetListAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _userAppService.GetListAsync(new GetIdentityUsersInput()));
        }
    }

    [Fact]
    public async Task GetListAsync_Should_Throw_AbpAuthorizationException_When_User_Lacks_Permission()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.User()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _userAppService.GetListAsync(new GetIdentityUsersInput()));
        }
    }

    [Fact]
    public async Task GetListAsync_Should_Return_Users_When_Admin_Has_Permission()
    {
        await GrantUsersPermissionToAdminRoleAsync();

        using (_principalAccessor.Change(SecurityTestPrincipals.Admin()))
        {
            var result = await _userAppService.GetListAsync(new GetIdentityUsersInput());

            // El usuario admin lo crean los datos iniciales de ABP.
            result.Items.ShouldContain(u => u.UserName == "admin");
        }
    }

    /// <summary>
    /// Otorga el permiso en la propia prueba para no depender del seed de datos.
    /// </summary>
    private Task GrantUsersPermissionToAdminRoleAsync()
    {
        return WithUnitOfWorkAsync(() =>
            GetRequiredService<IPermissionManager>()
                .SetForRoleAsync("admin", IdentityPermissions.Users.Default, true));
    }
}
