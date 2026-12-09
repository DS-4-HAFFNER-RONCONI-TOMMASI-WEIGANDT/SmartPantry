using System;
using System.Threading.Tasks;
using Shouldly;
using TP04.ExternalProducts;
using TP04.IntegrationMetrics;
using TP04.Permissions;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// HU-05: autorización real de IntegrationMetricsAppService (SecurityTestModule).
///
///  - Anónimo: rechazado.
///  - Usuario común: rechazado; las métricas son solo para el administrador.
///  - Admin con TP04.IntegrationMetrics: obtiene el resumen.
///
/// Cada prueba carga un registro real, así un método sin autorización devuelve
/// datos (y la prueba de rechazo falla) en lugar de un resumen vacío que lo disimule.
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class IntegrationMetricsAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    private readonly IIntegrationMetricsAppService _metricsAppService;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public IntegrationMetricsAuthorization_Tests()
    {
        _metricsAppService = GetRequiredService<IIntegrationMetricsAppService>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        await InsertCallLogAsync();

        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput()));
        }
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Throw_AbpAuthorizationException_When_User_Lacks_Permission()
    {
        await InsertCallLogAsync();

        using (_principalAccessor.Change(SecurityTestPrincipals.User()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput()));
        }
    }

    [Fact]
    public async Task GetSummaryAsync_Should_Return_Summary_When_Admin_Has_Permission()
    {
        await GrantMetricsPermissionToAdminRoleAsync();
        await InsertCallLogAsync();

        using (_principalAccessor.Change(SecurityTestPrincipals.Admin()))
        {
            var summary = await _metricsAppService.GetSummaryAsync(new GetIntegrationMetricsInput());

            summary.TotalCalls.ShouldBe(1);
        }
    }

    // ---------- Ayudantes ----------

    /// <summary>
    /// Otorga el permiso en la propia prueba para no depender del seed de datos.
    /// </summary>
    private Task GrantMetricsPermissionToAdminRoleAsync()
    {
        return WithUnitOfWorkAsync(() =>
            GetRequiredService<IPermissionManager>()
                .SetForRoleAsync("admin", TP04Permissions.IntegrationMetrics.Default, true));
    }

    /// <summary>Carga un registro de llamada por repositorio: no pasa por la autorización.</summary>
    private Task InsertCallLogAsync()
    {
        return WithUnitOfWorkAsync(() =>
            GetRequiredService<IRepository<ExternalApiCallLog, Guid>>().InsertAsync(
                new ExternalApiCallLog(
                    Guid.NewGuid(),
                    ExternalCallOperation.BarcodeLookup,
                    ExternalCallOutcome.Success,
                    150,
                    DateTime.UtcNow.AddHours(-1)),
                autoSave: true));
    }
}
