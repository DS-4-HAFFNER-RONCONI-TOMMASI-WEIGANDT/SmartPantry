using System;
using System.Threading.Tasks;
using Shouldly;
using TP04.PantryItems;
using TP04.Products;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Security;

/// <summary>
/// HU-04 / RF-15: las advertencias de la despensa son privadas. Con la autorización real
/// (SecurityTestModule) se comprueba que un anónimo es rechazado y que un usuario común
/// ve solo sus propias advertencias (regla de negocio 3).
/// </summary>
[Collection(TP04TestConsts.CollectionDefinitionName)]
public class PantryWarningAuthorization_Tests : TP04TestBase<SecurityTestModule>
{
    private static readonly Guid OtherUserId = new("3e5a7c9b-4d6f-4a8b-9c1d-2e4f6a8b0c12");

    private readonly IPantryWarningAppService _pantryWarningAppService;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public PantryWarningAuthorization_Tests()
    {
        _pantryWarningAppService = GetRequiredService<IPantryWarningAppService>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    [Fact]
    public async Task GetMyActiveListAsync_Should_Throw_AbpAuthorizationException_When_Anonymous()
    {
        using (_principalAccessor.Change(SecurityTestPrincipals.Anonymous()))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(
                () => _pantryWarningAppService.GetMyActiveListAsync());
        }
    }

    [Fact]
    public async Task GetMyActiveListAsync_Should_Return_Only_Own_Warnings_When_User_Is_Authenticated()
    {
        var userId = SecurityTestPrincipals.DefaultUserId;
        await InsertPantryItemAsync(userId, "7790000040001", "Leche");
        await InsertPantryItemAsync(OtherUserId, "7790000040002", "Yerba");
        await RunWorkerAsync();

        using (_principalAccessor.Change(SecurityTestPrincipals.User(userId)))
        {
            var result = await _pantryWarningAppService.GetMyActiveListAsync();

            result.Items.ShouldHaveSingleItem().ProductName.ShouldBe("Leche");
        }
    }

    private Task InsertPantryItemAsync(Guid ownerId, string barcode, string productName)
    {
        // Datos cargados directo por repositorio: no dependen de la autorización.
        // Vence mañana, así el worker le crea una advertencia.
        return WithUnitOfWorkAsync(async () =>
        {
            var product = await GetRequiredService<ProductManager>().CreateAsync(barcode, productName);
            await GetRequiredService<IRepository<Product, Guid>>().InsertAsync(product, autoSave: true);

            var item = new PantryItem(Guid.NewGuid(), ownerId, product.Id, GetToday().AddDays(1));
            await GetRequiredService<IRepository<PantryItem, Guid>>().InsertAsync(item, autoSave: true);
        });
    }

    private Task RunWorkerAsync()
    {
        // El worker no usa ICurrentUser: se ejecuta con el mismo manager y "hoy" de Argentina.
        return WithUnitOfWorkAsync(async () =>
        {
            await GetRequiredService<ExpirationWarningManager>().ProcessAsync(GetToday());
        });
    }

    private static DateOnly GetToday()
    {
        return ExpirationCalendar.GetToday(DateTime.UtcNow, ExpirationWarningConsts.DefaultTimeZoneId);
    }
}
