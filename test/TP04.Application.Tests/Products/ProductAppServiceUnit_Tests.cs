using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using TP04.PantryItems;
using TP04.Preferences;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Users;
using Xunit;

namespace TP04.Products
{
    /// <summary>
    /// RF-08 / RF-12: pruebas unitarias de ProductAppService.SaveFromExternalAsync.
    /// El resto de ProductAppService (crear a mano, editar, borrar, listar) se prueba
    /// contra una base en ProductAppService_Tests.
    ///
    /// Sin base de datos ni ABP levantado: los repositorios, el cliente de Open Food
    /// Facts, el registro de llamadas y el usuario actual son mocks de NSubstitute. Son
    /// reales ProductManager, ExternalCatalogGateway, PreferenceWarningCalculator y el
    /// mapeo Product → ProductDto, así se prueba el guardado de punta a punta.
    /// </summary>
    public class ProductAppServiceUnit_Tests
    {
        private const string Barcode = "3017620422003";

        private static readonly Guid UserId = Guid.NewGuid();

        // Lo que "hay guardado" en cada prueba.
        private readonly List<Product> _products = new();

        private readonly IRepository<Product, Guid> _productRepository;
        private readonly IRepository<UserPreference, Guid> _preferenceRepository;
        private readonly IExternalProductCatalogClient _catalogClient;
        private readonly ProductManager _productManager;
        private readonly ProductAppService _appService;

        public ProductAppServiceUnit_Tests()
        {
            // El mock aplica la condición recibida sobre la lista (igual que ProductManagerUnit_Tests).
            _productRepository = Substitute.For<IRepository<Product, Guid>>();
            _productRepository
                .FindAsync(Arg.Any<Expression<Func<Product, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call => _products.SingleOrDefault(call.Arg<Expression<Func<Product, bool>>>().Compile()));

            // Sin configurar devuelve null: el usuario no tiene preferencias.
            _preferenceRepository = Substitute.For<IRepository<UserPreference, Guid>>();
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.Id.Returns(UserId);

            _catalogClient = Substitute.For<IExternalProductCatalogClient>();

            // El mapeo real Product → ProductDto que usa ABP en la aplicación.
            var objectMapper = Substitute.For<IObjectMapper>();
            objectMapper
                .Map<Product, ProductDto>(Arg.Any<Product>())
                .Returns(call => new TP04ProductToProductDtoMapper().Map(call.Arg<Product>()));

            // DomainService y ApplicationService piden estos servicios a LazyServiceProvider;
            // en la aplicación lo completa ABP.
            var serviceProvider = Substitute.For<IAbpLazyServiceProvider>();
            serviceProvider.LazyGetService<IGuidGenerator>(Arg.Any<IGuidGenerator>())
                .Returns(SimpleGuidGenerator.Instance);
            serviceProvider.LazyGetService<IObjectMapper>(Arg.Any<Func<IServiceProvider, object>>())
                .Returns(objectMapper);

            _productManager = new ProductManager(_productRepository, Substitute.For<IRepository<PantryItem, Guid>>())
            {
                LazyServiceProvider = serviceProvider
            };

            _appService = new ProductAppService(
                _productRepository,
                _productManager,
                new ExternalCatalogGateway(_catalogClient, Substitute.For<IExternalCallRecorder>()),
                new PreferenceWarningCalculator(_preferenceRepository, currentUser, new PreferenceWarningEvaluator()))
            {
                LazyServiceProvider = serviceProvider
            };
        }

        // ---------------------------------------------------------------------
        // Found: se guarda (RF-08)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Insert_Product_When_Barcode_Is_New()
        {
            ProviderReturns(CompleteProduct());

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.AlreadyExisted.ShouldBeFalse();
            result.Product.ShouldNotBeNull();
            result.Product.Barcode.ShouldBe(Barcode);
            result.Product.Name.ShouldBe("Nutella");
            result.Product.AllergenTags.ShouldBe(new[] { "en:milk", "en:nuts" });

            await _productRepository.Received(1).InsertAsync(
                Arg.Is<Product>(p => p.Barcode == Barcode), true, Arg.Any<CancellationToken>());
            await _productRepository.DidNotReceive().UpdateAsync(
                Arg.Any<Product>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Update_Existing_Product_When_Barcode_Is_Already_Saved()
        {
            var existing = await _productManager.CreateAsync(Barcode, "Nombre viejo");
            _products.Add(existing);
            ProviderReturns(CompleteProduct());

            var result = await _appService.SaveFromExternalAsync(Save("  " + Barcode + "  "));

            // Regla de negocio 4: mismo producto, no se duplica el código.
            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.AlreadyExisted.ShouldBeTrue();
            result.Product!.Id.ShouldBe(existing.Id);
            result.Product.IngredientsText.ShouldBe("Azúcar, aceite de palma, avellanas, leche");

            await _productRepository.Received(1).UpdateAsync(existing, true, Arg.Any<CancellationToken>());
            await _productRepository.DidNotReceive().InsertAsync(
                Arg.Any<Product>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        // ---------------------------------------------------------------------
        // Sin producto: no se guarda nada
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Not_Save_When_Provider_Does_Not_Find_It()
        {
            _catalogClient.GetByBarcodeAsync(Barcode).Returns(Task.FromResult<ExternalProductDto?>(null));

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            ShouldNotHaveSaved(result, ExternalProductLookupStatus.NotFound);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Not_Save_When_Provider_Is_Rate_Limited()
        {
            _catalogClient
                .GetByBarcodeAsync(Barcode)
                .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            ShouldNotHaveSaved(result, ExternalProductLookupStatus.RateLimited);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Not_Save_When_Provider_Is_Unavailable()
        {
            _catalogClient
                .GetByBarcodeAsync(Barcode)
                .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            ShouldNotHaveSaved(result, ExternalProductLookupStatus.Unavailable);
        }

        // ---------------------------------------------------------------------
        // Advertencia por preferencias (RF-12 / HU-04)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_NoPreferences_When_User_Has_No_Preferences()
        {
            ProviderReturns(CompleteProduct());

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            result.PreferenceWarning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_Match_With_Saved_Data_When_Product_Has_Watched_Values()
        {
            ProviderReturns(CompleteProduct());
            PreferencesAre(new[] { "en:milk" }, new[] { "aceite de palma" });

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.PreferenceWarning.MatchedAllergens.ShouldBe(new[] { "en:milk" });
            result.PreferenceWarning.MatchedIngredients.ShouldBe(new[] { "aceite de palma" });
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_NotVerifiable_When_Saved_Product_Has_No_Ingredients_Nor_Allergens()
        {
            ProviderReturns(new ExternalProductDto { Barcode = Barcode, Name = "Sin datos" });
            PreferencesAre(new[] { "en:milk" }, new[] { "maní" });

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            // Regla de negocio 2: sin datos nunca es NoMatch.
            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Use_Saved_Data_When_Provider_Ingredients_Exceed_The_Limit()
        {
            // El Manager descarta los ingredientes que no entran en la columna: la
            // advertencia tiene que usar lo guardado (sin ingredientes), no lo recibido.
            var product = CompleteProduct();
            product.IngredientsText = "maní " + new string('x', ProductConsts.MaxIngredientsTextLength);
            product.AllergenTags = new List<string> { "en:milk" };
            ProviderReturns(product);
            PreferencesAre(Array.Empty<string>(), new[] { "maní" });

            var result = await _appService.SaveFromExternalAsync(Save(Barcode));

            result.Product!.IngredientsText.ShouldBeNull();
            result.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        // ---------------------------------------------------------------------

        private void ShouldNotHaveSaved(SaveExternalProductResultDto result, ExternalProductLookupStatus status)
        {
            result.Status.ShouldBe(status);
            result.Product.ShouldBeNull();
            result.AlreadyExisted.ShouldBeFalse();
            result.PreferenceWarning.ShouldBeNull();

            _productRepository.DidNotReceive().InsertAsync(Arg.Any<Product>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            _productRepository.DidNotReceive().UpdateAsync(Arg.Any<Product>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            _preferenceRepository.ReceivedCalls().ShouldBeEmpty();
        }

        private void PreferencesAre(string[] allergens, string[] ingredients)
        {
            var preference = new UserPreference(Guid.NewGuid(), UserId);
            preference.Update(allergens, ingredients, showAlerts: true);

            _preferenceRepository
                .FindAsync(Arg.Any<Expression<Func<UserPreference, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<UserPreference?>(preference));
        }

        private void ProviderReturns(ExternalProductDto product)
        {
            _catalogClient.GetByBarcodeAsync(Barcode).Returns(Task.FromResult<ExternalProductDto?>(product));
        }

        private static ExternalProductDto CompleteProduct()
        {
            return new ExternalProductDto
            {
                Barcode = Barcode,
                Name = "Nutella",
                Brand = "Ferrero",
                ImageUrl = "https://images.openfoodfacts.org/front.jpg",
                Categories = new List<string> { "Desayunos", "Untables" },
                IngredientsText = "Azúcar, aceite de palma, avellanas, leche",
                AllergenTags = new List<string> { "en:milk", "en:nuts" },
                NutriScore = "e",
                NovaGroup = 4
            };
        }

        private static SaveExternalProductDto Save(string barcode)
        {
            return new SaveExternalProductDto { Barcode = barcode };
        }
    }
}
