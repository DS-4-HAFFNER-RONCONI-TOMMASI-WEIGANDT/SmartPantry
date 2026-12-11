using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.Preferences;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;
using Xunit;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP07: pruebas unitarias de ExternalProductLookupAppService.
    /// TP final (RF-07 / RF-09): el AppService ahora usa ExternalCatalogGateway y devuelve
    /// también categorías, ingredientes, alérgenos, Nutri-Score y NOVA.
    ///
    /// IExternalProductCatalogClient e IExternalCallRecorder se reemplazan por mocks de
    /// NSubstitute: no se usa OpenFoodFactsProductCatalogClient, ni HttpClient, ni
    /// Internet, ni base de datos. El gateway es el real (con sus mocks), así se prueba
    /// la normalización de punta a punta. El AppService se instancia directamente con sus
    /// dependencias (ABP Unit Tests — Classes With Dependencies), sin levantar el módulo.
    ///
    /// TP final (RF-12): la advertencia por preferencias usa el PreferenceWarningCalculator
    /// real, con el repositorio de preferencias y el usuario actual simulados.
    /// </summary>
    public class ExternalProductLookupAppService_Tests
    {
        private const string ExistingBarcode = "3017620422003";
        private const string MissingBarcode = "0000000000000";

        private static readonly Guid CurrentUserId = Guid.NewGuid();

        private static readonly string[] AllFields =
        {
            ExternalProductLookupResultDto.NameField,
            ExternalProductLookupResultDto.BrandField,
            ExternalProductLookupResultDto.ImageUrlField,
            ExternalProductLookupResultDto.CategoriesField,
            ExternalProductLookupResultDto.IngredientsTextField,
            ExternalProductLookupResultDto.AllergenTagsField,
            ExternalProductLookupResultDto.NutriScoreField,
            ExternalProductLookupResultDto.NovaGroupField
        };

        private readonly IExternalProductCatalogClient _catalogClient;
        private readonly IExternalCallRecorder _callRecorder;
        private readonly IRepository<UserPreference, Guid> _preferenceRepository;
        private readonly ExternalProductLookupAppService _appService;

        public ExternalProductLookupAppService_Tests()
        {
            _catalogClient = Substitute.For<IExternalProductCatalogClient>();
            _callRecorder = Substitute.For<IExternalCallRecorder>();

            // Sin configurar, el repositorio devuelve null: el usuario no tiene preferencias.
            _preferenceRepository = Substitute.For<IRepository<UserPreference, Guid>>();
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.Id.Returns(CurrentUserId);

            _appService = new ExternalProductLookupAppService(
                new ExternalCatalogGateway(_catalogClient, _callRecorder),
                new PreferenceWarningCalculator(_preferenceRepository, currentUser, new PreferenceWarningEvaluator()));
        }

        // ---------------------------------------------------------------------
        // Producto encontrado
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_All_Data_When_Product_Is_Complete()
        {
            ClientReturns(CompleteProduct());

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Barcode.ShouldBe(ExistingBarcode);
            result.Name.ShouldBe("Nutella");
            result.Brand.ShouldBe("Ferrero");
            result.ImageUrl.ShouldBe("https://images.openfoodfacts.org/images/products/301/762/042/2003/front_en.jpg");
            result.Categories.ShouldBe(new[] { "Desayunos", "Untables dulces" });
            result.IngredientsText.ShouldBe("Azúcar, aceite de palma, avellanas 13%, leche desnatada en polvo");
            result.AllergenTags.ShouldBe(new[] { "en:milk", "en:nuts" });
            result.NutriScore.ShouldBe("e");
            result.NovaGroup.ShouldBe(4);
            result.MissingFields.ShouldBeEmpty();

            await _catalogClient.Received(1).GetByBarcodeAsync(ExistingBarcode);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Trim_Product_Data_When_Client_Returns_Spaces()
        {
            var product = CompleteProduct();
            product.Name = "  Nutella  ";
            product.Brand = " Ferrero ";
            product.ImageUrl = " https://images.openfoodfacts.org/front.jpg ";
            product.Categories = new List<string> { " Desayunos ", "   ", "Untables dulces " };
            product.NutriScore = " E ";
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Name.ShouldBe("Nutella");
            result.Brand.ShouldBe("Ferrero");
            result.ImageUrl.ShouldBe("https://images.openfoodfacts.org/front.jpg");
            result.Categories.ShouldBe(new[] { "Desayunos", "Untables dulces" });
            result.NutriScore.ShouldBe("e");
            result.MissingFields.ShouldBeEmpty();
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Trim_Barcode_When_Input_Has_Spaces()
        {
            ClientReturns(CompleteProduct());

            var result = await _appService.GetByBarcodeAsync(Search("  " + ExistingBarcode + "  "));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Barcode.ShouldBe(ExistingBarcode);

            await _catalogClient.Received(1).GetByBarcodeAsync(ExistingBarcode);
        }

        // ---------------------------------------------------------------------
        // Producto inexistente
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_NotFound_When_Client_Returns_Null()
        {
            _catalogClient
                .GetByBarcodeAsync(MissingBarcode)
                .Returns(Task.FromResult<ExternalProductDto?>(null));

            var result = await _appService.GetByBarcodeAsync(Search(MissingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
            result.Barcode.ShouldBe(MissingBarcode);
            ShouldHaveNoProductData(result);

            await _catalogClient.Received(1).GetByBarcodeAsync(MissingBarcode);
        }

        // ---------------------------------------------------------------------
        // Datos ausentes (RF-09)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Report_All_Fields_When_Provider_Omits_Everything()
        {
            ClientReturns(new ExternalProductDto { Barcode = ExistingBarcode });

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Barcode.ShouldBe(ExistingBarcode);
            result.Name.ShouldBeNull();
            result.Brand.ShouldBeNull();
            result.ImageUrl.ShouldBeNull();
            result.Categories.ShouldBeNull();
            result.IngredientsText.ShouldBeNull();
            result.AllergenTags.ShouldBeNull();
            result.NutriScore.ShouldBeNull();
            result.NovaGroup.ShouldBeNull();
            result.MissingFields.ShouldBe(AllFields);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Treat_Blank_Values_As_Missing_When_Provider_Sends_Spaces()
        {
            ClientReturns(new ExternalProductDto
            {
                Barcode = ExistingBarcode,
                Name = "   ",
                Brand = "",
                ImageUrl = "\t ",
                Categories = new List<string> { " ", "" },
                IngredientsText = "  ",
                AllergenTags = new List<string>(),
                NutriScore = " "
            });

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.MissingFields.ShouldBe(AllFields);
        }

        [Theory]
        [InlineData(ExternalProductLookupResultDto.NameField)]
        [InlineData(ExternalProductLookupResultDto.BrandField)]
        [InlineData(ExternalProductLookupResultDto.ImageUrlField)]
        [InlineData(ExternalProductLookupResultDto.CategoriesField)]
        [InlineData(ExternalProductLookupResultDto.IngredientsTextField)]
        [InlineData(ExternalProductLookupResultDto.AllergenTagsField)]
        [InlineData(ExternalProductLookupResultDto.NutriScoreField)]
        [InlineData(ExternalProductLookupResultDto.NovaGroupField)]
        public async Task GetByBarcodeAsync_Should_Report_Only_That_Field_When_One_Field_Is_Missing(string field)
        {
            var product = CompleteProduct();
            RemoveField(product, field);
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.MissingFields.ShouldBe(new[] { field });
        }

        // ---------------------------------------------------------------------
        // Nutri-Score y NOVA inválidos
        // ---------------------------------------------------------------------

        [Theory]
        [InlineData("unknown")]
        [InlineData("not-applicable")]
        [InlineData("f")]
        [InlineData("ab")]
        public async Task GetByBarcodeAsync_Should_Return_Null_NutriScore_When_Value_Is_Invalid(string nutriScore)
        {
            var product = CompleteProduct();
            product.NutriScore = nutriScore;
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.NutriScore.ShouldBeNull();
            result.MissingFields.ShouldBe(new[] { ExternalProductLookupResultDto.NutriScoreField });
        }

        [Theory]
        [InlineData("a")]
        [InlineData("C")]
        [InlineData("e")]
        public async Task GetByBarcodeAsync_Should_Return_Lowercase_NutriScore_When_Value_Is_Valid(string nutriScore)
        {
            var product = CompleteProduct();
            product.NutriScore = nutriScore;
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.NutriScore.ShouldBe(nutriScore.ToLowerInvariant());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        [InlineData(-1)]
        public async Task GetByBarcodeAsync_Should_Return_Null_NovaGroup_When_Value_Is_Out_Of_Range(int novaGroup)
        {
            var product = CompleteProduct();
            product.NovaGroup = novaGroup;
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.NovaGroup.ShouldBeNull();
            result.MissingFields.ShouldBe(new[] { ExternalProductLookupResultDto.NovaGroupField });
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        public async Task GetByBarcodeAsync_Should_Keep_NovaGroup_When_Value_Is_Between_1_And_4(int novaGroup)
        {
            var product = CompleteProduct();
            product.NovaGroup = novaGroup;
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.NovaGroup.ShouldBe(novaGroup);
        }

        // ---------------------------------------------------------------------
        // Criterio de alérgenos (RF-12 lo usa para "no verificable")
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Empty_Allergens_When_List_Is_Empty_And_Has_Ingredients()
        {
            var product = CompleteProduct();
            product.AllergenTags = new List<string>();
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            // Informado: tiene ingredientes y Open Food Facts no detectó alérgenos.
            result.AllergenTags.ShouldNotBeNull();
            result.AllergenTags.ShouldBeEmpty();
            result.MissingFields.ShouldNotContain(ExternalProductLookupResultDto.AllergenTagsField);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Null_Allergens_When_List_Is_Empty_And_Has_No_Ingredients()
        {
            var product = CompleteProduct();
            product.AllergenTags = new List<string>();
            product.IngredientsText = null;
            ClientReturns(product);

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            // No informado: sin ingredientes no se puede saber si tiene alérgenos.
            result.AllergenTags.ShouldBeNull();
            result.MissingFields.ShouldBe(new[]
            {
                ExternalProductLookupResultDto.IngredientsTextField,
                ExternalProductLookupResultDto.AllergenTagsField
            });
        }

        // ---------------------------------------------------------------------
        // Límite de solicitudes y proveedor no disponible
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_RateLimited_When_Client_Reports_Rate_Limit()
        {
            _catalogClient
                .GetByBarcodeAsync(ExistingBarcode)
                .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.RateLimited);
            result.Barcode.ShouldBe(ExistingBarcode);
            ShouldHaveNoProductData(result);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Unavailable_When_Client_Reports_Provider_Unavailable()
        {
            _catalogClient
                .GetByBarcodeAsync(ExistingBarcode)
                .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Unavailable);
            result.Barcode.ShouldBe(ExistingBarcode);
            ShouldHaveNoProductData(result);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Not_Hide_Unexpected_Errors_When_Client_Fails_Unexpectedly()
        {
            _catalogClient
                .GetByBarcodeAsync(ExistingBarcode)
                .Returns(Task.FromException<ExternalProductDto?>(new InvalidOperationException("Error inesperado")));

            await Should.ThrowAsync<InvalidOperationException>(async () =>
            {
                await _appService.GetByBarcodeAsync(Search(ExistingBarcode));
            });
        }

        // ---------------------------------------------------------------------
        // Registro de la llamada (HU-05)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Record_One_Call_When_Product_Is_Found()
        {
            ClientReturns(CompleteProduct());

            await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            await _callRecorder.Received(1).RecordAsync(Arg.Is<ExternalCallRecord>(r =>
                r.Operation == ExternalCallOperation.BarcodeLookup &&
                r.Outcome == ExternalCallOutcome.Success));
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Still_Respond_When_Recorder_Throws()
        {
            ClientReturns(CompleteProduct());
            _callRecorder
                .RecordAsync(Arg.Any<ExternalCallRecord>())
                .Returns(Task.FromException(new InvalidOperationException("Falla simulada del registro")));

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Name.ShouldBe("Nutella");
        }

        // ---------------------------------------------------------------------
        // Advertencia por preferencias (RF-12 / HU-04)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_NoPreferences_When_User_Has_No_Preferences()
        {
            ClientReturns(CompleteProduct());

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            result.PreferenceWarning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Match_With_Provider_Data_When_Product_Has_Watched_Values()
        {
            ClientReturns(CompleteProduct());
            PreferencesAre(new[] { "en:milk", "en:gluten" }, new[] { "Aceite de palma" });

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.PreferenceWarning.MatchedAllergens.ShouldBe(new[] { "en:milk" });
            result.PreferenceWarning.MatchedIngredients.ShouldBe(new[] { "Aceite de palma" });
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_NotVerifiable_When_Provider_Omits_Ingredients_And_Allergens()
        {
            ClientReturns(new ExternalProductDto { Barcode = ExistingBarcode, Name = "Sin datos" });
            PreferencesAre(new[] { "en:milk" }, new[] { "maní" });

            var result = await _appService.GetByBarcodeAsync(Search(ExistingBarcode));

            // Regla de negocio 2: sin datos nunca es NoMatch.
            result.PreferenceWarning.ShouldNotBeNull();
            result.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public async Task GetByBarcodeAsync_Should_Return_Null_Warning_Without_Reading_Preferences_When_Product_Is_Not_Found()
        {
            _catalogClient
                .GetByBarcodeAsync(MissingBarcode)
                .Returns(Task.FromResult<ExternalProductDto?>(null));

            var result = await _appService.GetByBarcodeAsync(Search(MissingBarcode));

            result.PreferenceWarning.ShouldBeNull();
            _preferenceRepository.ReceivedCalls().ShouldBeEmpty();
        }

        // ---------------------------------------------------------------------

        private void PreferencesAre(string[] allergens, string[] ingredients)
        {
            var preference = new UserPreference(Guid.NewGuid(), CurrentUserId);
            preference.Update(allergens, ingredients, showAlerts: true);

            _preferenceRepository
                .FindAsync(Arg.Any<Expression<Func<UserPreference, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<UserPreference?>(preference));
        }

        private void ClientReturns(ExternalProductDto product)
        {
            _catalogClient
                .GetByBarcodeAsync(ExistingBarcode)
                .Returns(Task.FromResult<ExternalProductDto?>(product));
        }

        private static ExternalProductDto CompleteProduct()
        {
            return new ExternalProductDto
            {
                Barcode = ExistingBarcode,
                Name = "Nutella",
                Brand = "Ferrero",
                ImageUrl = "https://images.openfoodfacts.org/images/products/301/762/042/2003/front_en.jpg",
                Categories = new List<string> { "Desayunos", "Untables dulces" },
                IngredientsText = "Azúcar, aceite de palma, avellanas 13%, leche desnatada en polvo",
                AllergenTags = new List<string> { "en:milk", "en:nuts" },
                NutriScore = "e",
                NovaGroup = 4
            };
        }

        private static void RemoveField(ExternalProductDto product, string field)
        {
            switch (field)
            {
                case ExternalProductLookupResultDto.NameField: product.Name = null; break;
                case ExternalProductLookupResultDto.BrandField: product.Brand = null; break;
                case ExternalProductLookupResultDto.ImageUrlField: product.ImageUrl = null; break;
                case ExternalProductLookupResultDto.CategoriesField: product.Categories = null; break;
                // Sin ingredientes pero CON alérgenos informados: solo falta este campo.
                case ExternalProductLookupResultDto.IngredientsTextField: product.IngredientsText = null; break;
                case ExternalProductLookupResultDto.AllergenTagsField: product.AllergenTags = null; break;
                case ExternalProductLookupResultDto.NutriScoreField: product.NutriScore = null; break;
                case ExternalProductLookupResultDto.NovaGroupField: product.NovaGroup = null; break;
                default: throw new ArgumentException($"Campo desconocido: {field}", nameof(field));
            }
        }

        private static void ShouldHaveNoProductData(ExternalProductLookupResultDto result)
        {
            result.Name.ShouldBeNull();
            result.Brand.ShouldBeNull();
            result.ImageUrl.ShouldBeNull();
            result.Categories.ShouldBeNull();
            result.IngredientsText.ShouldBeNull();
            result.AllergenTags.ShouldBeNull();
            result.NutriScore.ShouldBeNull();
            result.NovaGroup.ShouldBeNull();
            result.MissingFields.ShouldBeEmpty();
        }

        private static ExternalProductSearchDto Search(string barcode)
        {
            return new ExternalProductSearchDto { Barcode = barcode };
        }
    }
}
