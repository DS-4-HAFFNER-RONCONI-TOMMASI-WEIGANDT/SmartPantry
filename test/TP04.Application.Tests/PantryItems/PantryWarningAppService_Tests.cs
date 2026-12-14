using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using TP04.Products;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Users;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// HU-04 / RF-15: advertencias activas de la despensa del usuario actual.
    ///
    /// Las advertencias se generan con el mismo ExpirationWarningManager que usa el worker
    /// (sin esperar el temporizador). Usan AlwaysAllowAuthorizationService: [Authorize] lo
    /// cubren AppServiceAuthorization_Tests y PantryWarningAuthorization_Tests.
    /// </summary>
    public abstract class PantryWarningAppService_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
        where TStartupModule : IAbpModule
    {
        private static readonly Guid OtherUserId = new Guid("5a7c1e3d-2b4f-4c6a-8d9e-0f1a2b3c4d5e");

        private readonly IPantryWarningAppService _pantryWarningAppService;
        private readonly IRepository<PantryItem, Guid> _pantryItemRepository;
        private readonly IRepository<Product, Guid> _productRepository;
        private readonly ProductManager _productManager;
        private readonly ExpirationWarningManager _expirationWarningManager;
        private readonly ICurrentUser _currentUser;

        private int _nextBarcode = 1;

        protected PantryWarningAppService_Tests()
        {
            _pantryWarningAppService = GetRequiredService<IPantryWarningAppService>();
            _pantryItemRepository = GetRequiredService<IRepository<PantryItem, Guid>>();
            _productRepository = GetRequiredService<IRepository<Product, Guid>>();
            _productManager = GetRequiredService<ProductManager>();
            _expirationWarningManager = GetRequiredService<ExpirationWarningManager>();
            _currentUser = GetRequiredService<ICurrentUser>();
        }

        [Fact]
        public async Task GetMyActiveList_Should_Return_Empty_When_There_Are_No_Warnings()
        {
            await CreateItemAsync(CurrentUserId, "Arroz", GetToday().AddDays(30));
            await RunWorkerAsync();

            var result = await _pantryWarningAppService.GetMyActiveListAsync();

            result.Items.ShouldBeEmpty();
        }

        [Fact]
        public async Task GetMyActiveList_Should_Return_Only_Active_Warnings_Of_Current_User()
        {
            var today = GetToday();
            var mine = await CreateItemAsync(CurrentUserId, "Leche", today.AddDays(2));
            await CreateItemAsync(CurrentUserId, "Fideos", today.AddDays(30)); // fuera del umbral
            await CreateItemAsync(OtherUserId, "Producto ajeno", today.AddDays(1)); // de otro usuario
            await RunWorkerAsync();

            var result = await _pantryWarningAppService.GetMyActiveListAsync();

            var warning = result.Items.ShouldHaveSingleItem();
            warning.PantryItemId.ShouldBe(mine.Id);
            warning.ProductName.ShouldBe("Leche");
            warning.Type.ShouldBe(PantryWarningType.Expiration);
            warning.ExpirationDate.ShouldBe(today.AddDays(2));
            warning.IsExpired.ShouldBeFalse();
        }

        [Fact]
        public async Task GetMyActiveList_Should_Mark_Warning_As_Expired_When_Date_Has_Passed()
        {
            await CreateItemAsync(CurrentUserId, "Yogur", GetToday().AddDays(-1));
            await RunWorkerAsync();

            var result = await _pantryWarningAppService.GetMyActiveListAsync();

            result.Items.ShouldHaveSingleItem().IsExpired.ShouldBeTrue();
        }

        [Fact]
        public async Task GetMyActiveList_Should_Not_Return_Warning_When_Item_Was_Consumed()
        {
            var item = await CreateItemAsync(CurrentUserId, "Queso", GetToday().AddDays(1));
            await RunWorkerAsync();
            (await _pantryWarningAppService.GetMyActiveListAsync()).Items.Count.ShouldBe(1);

            // El usuario lo consume antes de la próxima ejecución del worker.
            await ChangeItemAsync(item.Id, i => i.MarkAsConsumed());

            (await _pantryWarningAppService.GetMyActiveListAsync()).Items.ShouldBeEmpty();
        }

        [Fact]
        public async Task GetMyActiveList_Should_Not_Return_Deactivated_Warning()
        {
            var item = await CreateItemAsync(CurrentUserId, "Manteca", GetToday().AddDays(1));
            await RunWorkerAsync();

            // El usuario corrige la fecha y el worker desactiva la advertencia.
            await ChangeItemAsync(item.Id, i => i.ChangeExpirationDate(GetToday().AddDays(60)));
            await RunWorkerAsync();

            (await _pantryWarningAppService.GetMyActiveListAsync()).Items.ShouldBeEmpty();
        }

        [Fact]
        public async Task GetMyActiveList_Should_Return_At_Most_The_Maximum_Number_Of_Warnings()
        {
            var today = GetToday();
            for (var i = 0; i < ExpirationWarningConsts.MaxListedWarnings + 1; i++)
            {
                await CreateItemAsync(CurrentUserId, $"Producto {i:000}", today.AddDays(1));
            }

            await RunWorkerAsync();

            var result = await _pantryWarningAppService.GetMyActiveListAsync();

            result.Items.Count.ShouldBe(ExpirationWarningConsts.MaxListedWarnings);
        }

        // ---------------------------------------------------------------------
        // Ayudas
        // ---------------------------------------------------------------------

        private Guid CurrentUserId => _currentUser.GetId();

        // "Hoy" con el mismo criterio que el worker (fecha de Argentina).
        private static DateOnly GetToday()
        {
            return ExpirationCalendar.GetToday(DateTime.UtcNow, ExpirationWarningConsts.DefaultTimeZoneId);
        }

        private Task RunWorkerAsync()
        {
            return _expirationWarningManager.ProcessAsync(GetToday());
        }

        private Task ChangeItemAsync(Guid itemId, Action<PantryItem> change)
        {
            return WithUnitOfWorkAsync(async () =>
            {
                var item = await _pantryItemRepository.GetAsync(itemId);
                change(item);
                await _pantryItemRepository.UpdateAsync(item);
            });
        }

        private async Task<PantryItem> CreateItemAsync(Guid ownerId, string productName, DateOnly? expirationDate)
        {
            var barcode = (7790000030000 + _nextBarcode++).ToString();
            var product = await _productManager.CreateAsync(barcode, productName);
            await _productRepository.InsertAsync(product, autoSave: true);

            var item = new PantryItem(Guid.NewGuid(), ownerId, product.Id, expirationDate);
            return await _pantryItemRepository.InsertAsync(item, autoSave: true);
        }
    }
}
