using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using TP04.PantryItems;
using TP04.Products;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12 / HU-04): integración obligatoria de las advertencias por
    /// preferencias en los cuatro flujos: consultar, guardar, agregar y listar.
    ///
    /// Las preferencias se guardan de verdad con UserPreferenceAppService (base SQLite en
    /// EfCorePreferenceWarningFlows_Tests). El cliente de Open Food Facts es el mock de
    /// NSubstitute que registra TP04ApplicationTestModule (sin Internet); el resto es real:
    /// AppServices, gateway, Manager, calculador, evaluador y repositorios.
    ///
    /// El usuario actual es el de FakeCurrentPrincipalAccessor; para otro usuario se usa
    /// ICurrentPrincipalAccessor.Change(...).
    /// </summary>
    public abstract class PreferenceWarningFlows_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
        where TStartupModule : IAbpModule
    {
        private const string MilkBarcode = "7790000000011";
        private const string NoDataBarcode = "7790000000028";
        private const string WaterBarcode = "7790000000035";

        private static readonly Guid OtherUserId = new("8d2f4b6a-1c3e-4f5a-9b7d-0e2c4a6f8b1d");

        private readonly IUserPreferenceAppService _preferenceAppService;
        private readonly IExternalProductLookupAppService _lookupAppService;
        private readonly IProductAppService _productAppService;
        private readonly IPantryItemAppService _pantryItemAppService;
        private readonly IExternalProductCatalogClient _catalogClient;
        private readonly ICurrentPrincipalAccessor _principalAccessor;

        protected PreferenceWarningFlows_Tests()
        {
            _preferenceAppService = GetRequiredService<IUserPreferenceAppService>();
            _lookupAppService = GetRequiredService<IExternalProductLookupAppService>();
            _productAppService = GetRequiredService<IProductAppService>();
            _pantryItemAppService = GetRequiredService<IPantryItemAppService>();
            _catalogClient = GetRequiredService<IExternalProductCatalogClient>();
            _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();

            // Productos que "devuelve" Open Food Facts en estas pruebas.
            ProviderReturns(new ExternalProductDto
            {
                Barcode = MilkBarcode,
                Name = "Dulce de leche",
                IngredientsText = "Leche entera, azúcar, glucosa, aceite de palma",
                AllergenTags = new List<string> { "en:milk" }
            });
            ProviderReturns(new ExternalProductDto
            {
                // Sin ingredientes ni alérgenos: no se puede verificar nada.
                Barcode = NoDataBarcode,
                Name = "Producto sin datos"
            });
            ProviderReturns(new ExternalProductDto
            {
                // Informa ingredientes y que no detectó alérgenos (lista vacía).
                Barcode = WaterBarcode,
                Name = "Agua mineral",
                IngredientsText = "Agua mineral natural",
                AllergenTags = new List<string>()
            });
        }

        // ---------------------------------------------------------------------
        // Consultar (datos del proveedor)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Match_When_Product_Has_Watched_Allergen_And_Ingredient()
        {
            await SavePreferencesAsync(new[] { "en:milk", "en:gluten" }, new[] { "aceite de palma" });

            var result = await _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = MilkBarcode });

            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.PreferenceWarning.MatchedAllergens.ShouldBe(new[] { "en:milk" });
            result.PreferenceWarning.MatchedIngredients.ShouldBe(new[] { "aceite de palma" });
            result.PreferenceWarning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_NotVerifiable_And_Never_NoMatch_When_Product_Has_No_Data()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, new[] { "maní" });

            var result = await _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = NoDataBarcode });

            // Regla de negocio 2.
            result.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
            result.PreferenceWarning.Status.ShouldNotBe(PreferenceCheckStatus.NoMatch);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Warning_With_ShowAlerts_False_When_User_Turned_Alerts_Off()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, Array.Empty<string>(), showAlerts: false);

            var result = await _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = MilkBarcode });

            // Se calcula igual; la pantalla decide no mostrarla.
            result.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.PreferenceWarning.ShowAlerts.ShouldBeFalse();
        }

        // ---------------------------------------------------------------------
        // Guardar (datos guardados)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_Match_When_Saved_Product_Has_Watched_Allergen()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, Array.Empty<string>());

            var result = await _productAppService.SaveFromExternalAsync(new SaveExternalProductDto { Barcode = MilkBarcode });

            result.Product.ShouldNotBeNull();
            result.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.PreferenceWarning.MatchedAllergens.ShouldBe(new[] { "en:milk" });
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_NotVerifiable_When_Saved_Product_Has_No_Data()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, new[] { "maní" });

            var result = await _productAppService.SaveFromExternalAsync(new SaveExternalProductDto { Barcode = NoDataBarcode });

            result.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        // ---------------------------------------------------------------------
        // Agregar a la despensa (datos guardados)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task CreateAsync_Should_Return_Match_When_Product_Has_Watched_Ingredient()
        {
            await SavePreferencesAsync(Array.Empty<string>(), new[] { "Aceite de Palma" });
            var productId = await SaveProductAsync(MilkBarcode);

            var item = await _pantryItemAppService.CreateAsync(new CreatePantryItemDto { ProductId = productId });

            item.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.Match);
            item.PreferenceWarning.MatchedIngredients.ShouldBe(new[] { "Aceite de Palma" });
        }

        [Fact]
        public async Task CreateAsync_Should_Return_NotVerifiable_And_Never_NoMatch_When_Product_Has_No_Data()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, new[] { "maní" });
            var productId = await SaveProductAsync(NoDataBarcode);

            var item = await _pantryItemAppService.CreateAsync(new CreatePantryItemDto { ProductId = productId });

            item.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
            item.PreferenceWarning.Status.ShouldNotBe(PreferenceCheckStatus.NoMatch);
        }

        // ---------------------------------------------------------------------
        // Listar Mi despensa (datos guardados, preferencias cargadas una vez)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetListAsync_Should_Return_The_Warning_Of_Each_Item_When_Listing()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, Array.Empty<string>());
            await AddToPantryAsync(MilkBarcode);
            await AddToPantryAsync(WaterBarcode);
            await AddToPantryAsync(NoDataBarcode);

            var list = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            list.Items.Count.ShouldBe(3);
            StatusOf(list.Items, "Dulce de leche").ShouldBe(PreferenceCheckStatus.Match);
            StatusOf(list.Items, "Agua mineral").ShouldBe(PreferenceCheckStatus.NoMatch);
            StatusOf(list.Items, "Producto sin datos").ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public async Task GetListAsync_Should_Reflect_New_Preferences_When_User_Changes_Them()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, Array.Empty<string>());
            await AddToPantryAsync(MilkBarcode);

            await SavePreferencesAsync(new[] { "en:peanuts" }, Array.Empty<string>());
            var list = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            // La advertencia no se guarda: se recalcula con las preferencias de ahora.
            list.Items.Single().PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
        }

        // ---------------------------------------------------------------------
        // Sin preferencias y otro usuario
        // ---------------------------------------------------------------------

        [Fact]
        public async Task All_Flows_Should_Return_NoPreferences_When_User_Has_No_Preferences()
        {
            var lookup = await _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = MilkBarcode });
            var saved = await _productAppService.SaveFromExternalAsync(new SaveExternalProductDto { Barcode = MilkBarcode });
            var item = await _pantryItemAppService.CreateAsync(new CreatePantryItemDto { ProductId = saved.Product!.Id });
            var list = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            lookup.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            saved.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            item.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            list.Items.Single().PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            lookup.PreferenceWarning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public async Task Flows_Should_Use_The_Preferences_Of_The_Current_User_When_Users_Watch_Different_Things()
        {
            await SavePreferencesAsync(new[] { "en:milk" }, Array.Empty<string>());
            var productId = await SaveProductAsync(MilkBarcode);

            using (_principalAccessor.Change(UserPrincipal(OtherUserId)))
            {
                // Regla de negocio 3: el otro usuario vigila otra cosa y tiene su propia despensa.
                await SavePreferencesAsync(new[] { "en:peanuts" }, Array.Empty<string>());
                await _pantryItemAppService.CreateAsync(new CreatePantryItemDto { ProductId = productId });

                var otherLookup = await _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = MilkBarcode });
                var otherList = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

                otherLookup.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
                otherList.Items.Single().PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
            }

            var myLookup = await _lookupAppService.GetByBarcodeAsync(new ExternalProductSearchDto { Barcode = MilkBarcode });
            myLookup.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.Match);
        }

        // ---------------------------------------------------------------------

        private Task SavePreferencesAsync(string[] allergens, string[] ingredients, bool showAlerts = true)
        {
            return _preferenceAppService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = allergens.ToList(),
                WatchedIngredients = ingredients.ToList(),
                ShowAlerts = showAlerts
            });
        }

        private async Task<Guid> SaveProductAsync(string barcode)
        {
            var saved = await _productAppService.SaveFromExternalAsync(new SaveExternalProductDto { Barcode = barcode });
            return saved.Product!.Id;
        }

        private async Task AddToPantryAsync(string barcode)
        {
            var productId = await SaveProductAsync(barcode);
            await _pantryItemAppService.CreateAsync(new CreatePantryItemDto { ProductId = productId });
        }

        private static PreferenceCheckStatus StatusOf(IEnumerable<PantryItemDto> items, string productName)
        {
            return items.Single(i => i.ProductName == productName).PreferenceWarning!.Status;
        }

        private void ProviderReturns(ExternalProductDto product)
        {
            _catalogClient.GetByBarcodeAsync(product.Barcode).Returns(Task.FromResult<ExternalProductDto?>(product));
        }

        private static ClaimsPrincipal UserPrincipal(Guid userId)
        {
            return new ClaimsPrincipal(new ClaimsIdentity(new List<Claim>
            {
                new Claim(AbpClaimTypes.UserId, userId.ToString()),
                new Claim(AbpClaimTypes.UserName, "otro")
            }));
        }
    }
}
