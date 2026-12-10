using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.ExternalProducts;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Validation;
using Xunit;

namespace TP04.Products
{
    /// <summary>
    /// TP final (RF-08): guardar un producto de Open Food Facts desde ProductAppService.
    ///
    /// El cliente de Open Food Facts es un mock de NSubstitute registrado en
    /// TP04ApplicationTestModule (sin Internet). El resto es real: ExternalCatalogGateway,
    /// ProductManager, el repositorio y la base SQLite (EfCoreProductSaveFromExternal_Tests).
    /// No es una unitaria pura porque ProductAppService hereda de CrudAppService, que
    /// necesita la infraestructura de ABP para crearse.
    /// </summary>
    public abstract class ProductSaveFromExternal_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
        where TStartupModule : IAbpModule
    {
        private const string Barcode = "3017620422003";

        private readonly IProductAppService _productAppService;
        private readonly IExternalProductCatalogClient _catalogClient;
        private readonly IRepository<Product, Guid> _productRepository;

        protected ProductSaveFromExternal_Tests()
        {
            _productAppService = GetRequiredService<IProductAppService>();
            _catalogClient = GetRequiredService<IExternalProductCatalogClient>();
            _productRepository = GetRequiredService<IRepository<Product, Guid>>();
        }

        // ---------------------------------------------------------------------
        // Found: se guarda (RF-08)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Product_When_Provider_Finds_It()
        {
            ProviderReturns(Barcode, CompleteProduct(Barcode));

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.AlreadyExisted.ShouldBeFalse();
            result.Product.ShouldNotBeNull();
            result.Product.Barcode.ShouldBe(Barcode);
            result.Product.Name.ShouldBe("Nutella");
            result.Product.Brand.ShouldBe("Ferrero");
            result.Product.ImageUrl.ShouldBe("https://images.openfoodfacts.org/front.jpg");
            result.Product.Categories.ShouldBe(new[] { "Desayunos", "Untables" });
            result.Product.IngredientsText.ShouldBe("Azúcar, aceite de palma, avellanas, leche");
            result.Product.AllergenTags.ShouldBe(new[] { "en:milk", "en:nuts" });
            result.Product.NutriScore.ShouldBe("e");
            result.Product.NovaGroup.ShouldBe(4);

            // Quedó guardado en la base.
            var saved = await _productRepository.GetAsync(result.Product.Id);
            saved.Barcode.ShouldBe(Barcode);
            saved.NutriScore.ShouldBe("e");
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Keep_A_Single_Product_When_Saved_Twice()
        {
            // Integración obligatoria RF-08: guardar dos veces el mismo código no duplica.
            ProviderReturns(Barcode, CompleteProduct(Barcode));

            var first = await _productAppService.SaveFromExternalAsync(Save(Barcode));
            var second = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            second.AlreadyExisted.ShouldBeTrue();
            second.Product!.Id.ShouldBe(first.Product!.Id);
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Not_Duplicate_When_Barcode_Has_Spaces()
        {
            ProviderReturns(Barcode, CompleteProduct(Barcode));

            await _productAppService.SaveFromExternalAsync(Save(Barcode));
            var second = await _productAppService.SaveFromExternalAsync(Save("  " + Barcode + "  "));

            second.AlreadyExisted.ShouldBeTrue();
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);

            // Al proveedor se le consulta siempre el código sin espacios.
            await _catalogClient.Received(2).GetByBarcodeAsync(Barcode);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Update_Existing_Product_And_Keep_Its_Name()
        {
            // Un producto cargado a mano (o corregido por un admin) conserva nombre y marca.
            var manual = await _productAppService.CreateAsync(new CreateProductDto
            {
                Barcode = Barcode,
                Name = "Nutella 350 g",
                Brand = "Ferrero Argentina"
            });
            ProviderReturns(Barcode, CompleteProduct(Barcode));

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.AlreadyExisted.ShouldBeTrue();
            result.Product!.Id.ShouldBe(manual.Id);
            result.Product.Name.ShouldBe("Nutella 350 g");
            result.Product.Brand.ShouldBe("Ferrero Argentina");
            result.Product.NutriScore.ShouldBe("e");
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Use_Barcode_As_Name_When_Provider_Omits_It()
        {
            // RF-09: no se inventa un nombre.
            var product = CompleteProduct(Barcode);
            product.Name = null;
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Product!.Name.ShouldBe(Barcode);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Truncated_Data_And_Not_Fail_When_Provider_Data_Is_Too_Long()
        {
            // Nombre de 151 caracteres, marca de 101 y categorías de más de 2000: antes lanzaba
            // ArgumentException (HTTP 500). Ahora se guarda recortado.
            var product = CompleteProduct(Barcode);
            product.Name = new string('A', 100) + new string('B', 51);
            product.Brand = new string('M', 101);
            product.Categories = Enumerable.Range(1, 300).Select(i => $"Categoria numero {i:000}").ToList();
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Product.ShouldNotBeNull();
            result.Product.Name.Length.ShouldBe(ProductConsts.MaxNameLength);
            result.Product.Brand!.Length.ShouldBe(ProductConsts.MaxBrandLength);
            result.Product.Categories!.Count.ShouldBeGreaterThan(0);
            result.Product.Categories.Count.ShouldBeLessThan(300);
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Null_Ingredients_And_Not_Fail_When_They_Exceed_The_Limit()
        {
            // Antes lanzaba ArgumentException (HTTP 500) y no se podía guardar el producto.
            var product = CompleteProduct(Barcode);
            product.IngredientsText = new string('i', ProductConsts.MaxIngredientsTextLength + 1);
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Product.ShouldNotBeNull();
            result.Product.IngredientsText.ShouldBeNull();
            result.Product.AllergenTags.ShouldBe(new[] { "en:milk", "en:nuts" });
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Null_Allergens_And_Not_Fail_When_They_Exceed_The_Limit()
        {
            var product = CompleteProduct(Barcode);
            product.AllergenTags = Enumerable.Range(1, 100).Select(i => $"en:alergeno-numero-{i:000}").ToList();
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Product.ShouldNotBeNull();
            result.Product.AllergenTags.ShouldBeNull();
            result.Product.IngredientsText.ShouldBe("Azúcar, aceite de palma, avellanas, leche");
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Without_Image_And_Not_Fail_When_ImageUrl_Exceeds_The_Limit()
        {
            var product = CompleteProduct(Barcode);
            product.ImageUrl = "https://images.openfoodfacts.org/" + new string('a', ProductConsts.MaxImageUrlLength);
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Product.ShouldNotBeNull();
            result.Product.ImageUrl.ShouldBeNull();
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Keep_Saved_Data_When_Provider_Later_Sends_Data_Over_The_Limit()
        {
            ProviderReturns(Barcode, CompleteProduct(Barcode));
            await _productAppService.SaveFromExternalAsync(Save(Barcode));

            var overLimit = CompleteProduct(Barcode);
            overLimit.ImageUrl = "https://images.openfoodfacts.org/" + new string('a', ProductConsts.MaxImageUrlLength);
            overLimit.IngredientsText = new string('i', ProductConsts.MaxIngredientsTextLength + 1);
            overLimit.AllergenTags = Enumerable.Range(1, 100).Select(i => $"en:alergeno-numero-{i:000}").ToList();
            ProviderReturns(Barcode, overLimit);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.AlreadyExisted.ShouldBeTrue();
            result.Product!.ImageUrl.ShouldBe("https://images.openfoodfacts.org/front.jpg");
            result.Product.IngredientsText.ShouldBe("Azúcar, aceite de palma, avellanas, leche");
            result.Product.AllergenTags.ShouldBe(new[] { "en:milk", "en:nuts" });
            (await CountByBarcodeAsync(Barcode)).ShouldBe(1);
        }

        // ---------------------------------------------------------------------
        // Estados sin producto: no se guarda nada
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_NotFound_And_Not_Save_When_Provider_Has_No_Product()
        {
            _catalogClient.GetByBarcodeAsync(Barcode).Returns(Task.FromResult<ExternalProductDto?>(null));

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.NotFound);
            result.Product.ShouldBeNull();
            result.AlreadyExisted.ShouldBeFalse();
            (await CountByBarcodeAsync(Barcode)).ShouldBe(0);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_RateLimited_And_Not_Save_When_Provider_Limits_Requests()
        {
            _catalogClient.GetByBarcodeAsync(Barcode)
                .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogRateLimitException("HTTP 429 simulado")));

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.RateLimited);
            result.Product.ShouldBeNull();
            (await CountByBarcodeAsync(Barcode)).ShouldBe(0);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Return_Unavailable_And_Not_Save_When_Provider_Fails()
        {
            _catalogClient.GetByBarcodeAsync(Barcode)
                .Returns(Task.FromException<ExternalProductDto?>(new ExternalCatalogUnavailableException("Proveedor caído simulado")));

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Unavailable);
            result.Product.ShouldBeNull();
            (await CountByBarcodeAsync(Barcode)).ShouldBe(0);
        }

        // ---------------------------------------------------------------------
        // Contrato con ExternalCatalogGateway (normalización de RF-07)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Null_When_Provider_Sends_Invalid_NutriScore_Or_Nova()
        {
            // El gateway convierte "unknown" y NOVA fuera de 1-4 en null antes de guardar.
            // Si esta prueba falla con ArgumentException, el gateway no está normalizando.
            var product = CompleteProduct(Barcode);
            product.NutriScore = "unknown";
            product.NovaGroup = 9;
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Status.ShouldBe(ExternalProductLookupStatus.Found);
            result.Product!.NutriScore.ShouldBeNull();
            result.Product.NovaGroup.ShouldBeNull();
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Empty_Allergens_When_Provider_Has_Ingredients()
        {
            // Criterio de RF-07: lista vacía + ingredientes = "sin alérgenos detectados".
            var product = CompleteProduct(Barcode);
            product.AllergenTags = new List<string>();
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Product!.AllergenTags.ShouldNotBeNull();
            result.Product.AllergenTags.ShouldBeEmpty();
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Null_Allergens_When_Provider_Has_No_Ingredients()
        {
            // Criterio de RF-07: lista vacía sin ingredientes = "no informado" (null).
            var product = CompleteProduct(Barcode);
            product.AllergenTags = new List<string>();
            product.IngredientsText = null;
            ProviderReturns(Barcode, product);

            var result = await _productAppService.SaveFromExternalAsync(Save(Barcode));

            result.Product!.AllergenTags.ShouldBeNull();
        }

        // ---------------------------------------------------------------------
        // Validación de la entrada
        // ---------------------------------------------------------------------

        [Theory]
        [InlineData("")]
        [InlineData("abc12345")]
        [InlineData("1234567")]
        [InlineData("123456789012345")]
        public async Task SaveFromExternalAsync_Should_Throw_Validation_When_Barcode_Is_Invalid(string barcode)
        {
            await Should.ThrowAsync<AbpValidationException>(async () =>
            {
                await _productAppService.SaveFromExternalAsync(Save(barcode));
            });

            // Con una entrada inválida ni siquiera se consulta al proveedor.
            await _catalogClient.Received(0).GetByBarcodeAsync(Arg.Any<string>());
        }

        // ---------------------------------------------------------------------

        private void ProviderReturns(string barcode, ExternalProductDto product)
        {
            _catalogClient.GetByBarcodeAsync(barcode).Returns(Task.FromResult<ExternalProductDto?>(product));
        }

        private async Task<int> CountByBarcodeAsync(string barcode)
        {
            return (await _productRepository.GetListAsync(p => p.Barcode == barcode)).Count;
        }

        private static SaveExternalProductDto Save(string barcode)
        {
            return new SaveExternalProductDto { Barcode = barcode };
        }

        private static ExternalProductDto CompleteProduct(string barcode)
        {
            return new ExternalProductDto
            {
                Barcode = barcode,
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
    }
}
