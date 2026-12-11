using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.PantryItems;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Xunit;

namespace TP04.Products
{
    /// <summary>
    /// RF-08: pruebas unitarias de ProductManager. Los repositorios son mocks de
    /// NSubstitute que responden con listas en memoria: no se usa base de datos ni se
    /// levanta ABP. Las mismas reglas contra una base están en ProductManager_Tests.
    /// </summary>
    public class ProductManagerUnit_Tests
    {
        private const string Barcode = "7790000000001";

        // Lo que "hay guardado" en cada prueba.
        private readonly List<Product> _products = new();
        private readonly List<PantryItem> _pantryItems = new();

        private readonly ProductManager _manager;

        public ProductManagerUnit_Tests()
        {
            // El mock aplica la condición recibida sobre la lista: si el manager buscara
            // por otro dato, la prueba lo detecta.
            var productRepository = Substitute.For<IRepository<Product, Guid>>();
            productRepository
                .FindAsync(Arg.Any<Expression<Func<Product, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call => _products.SingleOrDefault(call.Arg<Expression<Func<Product, bool>>>().Compile()));

            var pantryItemRepository = Substitute.For<IRepository<PantryItem, Guid>>();
            pantryItemRepository.GetQueryableAsync().Returns(_ => _pantryItems.AsQueryable());

            var asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
            asyncExecuter
                .CountAsync(Arg.Any<IQueryable<PantryItem>>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<IQueryable<PantryItem>>().Count());

            // DomainService pide a LazyServiceProvider el generador de Ids y el ejecutor
            // de consultas; en la aplicación lo completa ABP.
            var serviceProvider = Substitute.For<IAbpLazyServiceProvider>();
            serviceProvider.LazyGetService<IGuidGenerator>(Arg.Any<IGuidGenerator>())
                .Returns(SimpleGuidGenerator.Instance);
            serviceProvider.LazyGetRequiredService<IAsyncQueryableExecuter>().Returns(asyncExecuter);

            _manager = new ProductManager(productRepository, pantryItemRepository)
            {
                LazyServiceProvider = serviceProvider
            };
        }

        // ---------- Crear y modificar ----------

        [Fact]
        public async Task CreateAsync_Should_Return_Normalized_Product_When_Barcode_Is_New()
        {
            var product = await _manager.CreateAsync($"  {Barcode} ", " Yerba ", " Marca ");

            product.Id.ShouldNotBe(Guid.Empty);
            product.Barcode.ShouldBe(Barcode);
            product.Name.ShouldBe("Yerba");
            product.Brand.ShouldBe("Marca");
        }

        [Fact]
        public async Task CreateAsync_Should_Throw_DuplicateBarcode_When_Barcode_With_Spaces_Exists()
        {
            AddProduct(Barcode);

            var exception = await Should.ThrowAsync<BusinessException>(
                () => _manager.CreateAsync($" {Barcode} ", "Yerba"));

            exception.Code.ShouldBe(TP04DomainErrorCodes.ProductDuplicateBarcode);
        }

        [Fact]
        public async Task UpdateAsync_Should_Change_Data_When_Barcode_Stays_The_Same()
        {
            var product = AddProduct(Barcode);

            await _manager.UpdateAsync(product, Barcode, "Nombre nuevo", "Marca nueva");

            product.Name.ShouldBe("Nombre nuevo");
            product.Brand.ShouldBe("Marca nueva");
        }

        [Fact]
        public async Task UpdateAsync_Should_Change_Barcode_When_It_Is_Free()
        {
            var product = AddProduct(Barcode);

            await _manager.UpdateAsync(product, "7790000000002", "Yerba", null);

            product.Barcode.ShouldBe("7790000000002");
        }

        [Fact]
        public async Task UpdateAsync_Should_Throw_And_Keep_State_When_Barcode_Belongs_To_Another_Product()
        {
            var product = AddProduct(Barcode);
            AddProduct("7790000000002");

            var exception = await Should.ThrowAsync<BusinessException>(
                () => _manager.UpdateAsync(product, "7790000000002", "Nombre nuevo", null));

            exception.Code.ShouldBe(TP04DomainErrorCodes.ProductDuplicateBarcode);
            product.Barcode.ShouldBe(Barcode);
            product.Name.ShouldBe("Producto");
        }

        // ---------- Guardar desde el catálogo externo ----------

        [Fact]
        public async Task SaveFromExternalAsync_Should_Create_Product_With_External_Data_When_Barcode_Is_New()
        {
            var result = await _manager.SaveFromExternalAsync(Barcode, "Leche", "Marca", new ProductExternalData
            {
                ImageUrl = "https://images.test/leche.jpg",
                Categories = new List<string> { "Lácteos", "Leches" },
                IngredientsText = "Leche entera",
                AllergenTags = new List<string> { "en:milk" },
                NutriScore = "b",
                NovaGroup = 1
            });

            result.AlreadyExisted.ShouldBeFalse();
            var product = result.Product;
            product.Barcode.ShouldBe(Barcode);
            product.Name.ShouldBe("Leche");
            product.Brand.ShouldBe("Marca");
            product.ImageUrl.ShouldBe("https://images.test/leche.jpg");
            product.GetCategories().ShouldBe(new[] { "Lácteos", "Leches" });
            product.IngredientsText.ShouldBe("Leche entera");
            product.GetAllergenTags().ShouldBe(new[] { "en:milk" });
            product.NutriScore.ShouldBe("b");
            product.NovaGroup.ShouldBe(1);
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Reuse_Product_And_Keep_Name_And_Brand_When_It_Exists()
        {
            var existing = AddProduct(Barcode);

            var result = await _manager.SaveFromExternalAsync(
                $" {Barcode} ", "Otro nombre", "Otra marca", new ProductExternalData { IngredientsText = "Agua" });

            result.AlreadyExisted.ShouldBeTrue();
            result.Product.ShouldBeSameAs(existing);
            existing.Name.ShouldBe("Producto");
            existing.Brand.ShouldBeNull();
            existing.IngredientsText.ShouldBe("Agua");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task SaveFromExternalAsync_Should_Use_Barcode_As_Name_When_Provider_Omits_It(string? name)
        {
            var result = await _manager.SaveFromExternalAsync(Barcode, name, " ", new ProductExternalData());

            result.Product.Name.ShouldBe(Barcode);
            result.Product.Brand.ShouldBeNull();
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Truncate_Name_And_Brand_When_They_Exceed_The_Limit()
        {
            var name = new string('n', ProductConsts.MaxNameLength + 1);
            var brand = new string('m', ProductConsts.MaxBrandLength + 1);

            var result = await _manager.SaveFromExternalAsync(Barcode, name, brand, new ProductExternalData());

            result.Product.Name.ShouldBe(new string('n', ProductConsts.MaxNameLength - 1) + "…");
            result.Product.Brand.ShouldBe(new string('m', ProductConsts.MaxBrandLength));
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Not_Split_An_Emoji_When_Truncating()
        {
            // El emoji ocupa dos char y el corte cae justo en el medio.
            var brand = new string('m', ProductConsts.MaxBrandLength - 1) + "😀";

            var result = await _manager.SaveFromExternalAsync(Barcode, "Leche", brand, new ProductExternalData());

            result.Product.Brand.ShouldBe(new string('m', ProductConsts.MaxBrandLength - 1));
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Keep_Only_Whole_Categories_That_Fit()
        {
            var longCategory = new string('c', ProductConsts.MaxCategoriesLength - 10);

            var result = await _manager.SaveFromExternalAsync(Barcode, "Leche", null, new ProductExternalData
            {
                Categories = new List<string>
                {
                    " ",
                    new('x', ProductConsts.MaxCategoriesLength + 1),
                    longCategory,
                    "no entra en el límite"
                }
            });

            result.Product.GetCategories().ShouldBe(new[] { longCategory });
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Save_Null_When_New_Product_Data_Exceeds_The_Limit()
        {
            var result = await _manager.SaveFromExternalAsync(Barcode, "Leche", null, DataOverTheLimit());

            // null = no informado: la advertencia de preferencias da "no verificable".
            result.Product.ImageUrl.ShouldBeNull();
            result.Product.IngredientsText.ShouldBeNull();
            result.Product.GetAllergenTags().ShouldBeNull();
        }

        [Fact]
        public async Task SaveFromExternalAsync_Should_Keep_Previous_Data_When_New_Data_Exceeds_The_Limit()
        {
            var existing = AddProduct(Barcode);
            existing.UpdateExternalData(new ProductExternalData
            {
                ImageUrl = "https://images.test/leche.jpg",
                IngredientsText = "Leche entera",
                AllergenTags = new List<string> { "en:milk" }
            }, DateTime.UtcNow);

            await _manager.SaveFromExternalAsync(Barcode, "Leche", null, DataOverTheLimit());

            existing.ImageUrl.ShouldBe("https://images.test/leche.jpg");
            existing.IngredientsText.ShouldBe("Leche entera");
            existing.GetAllergenTags().ShouldBe(new[] { "en:milk" });
        }

        // ---------- Producto en uso ----------

        [Fact]
        public async Task EnsureNotInUseAsync_Should_Not_Throw_When_Only_Other_Products_Are_In_A_Pantry()
        {
            _pantryItems.Add(new PantryItem(Guid.NewGuid(), Guid.NewGuid(), productId: Guid.NewGuid()));

            await Should.NotThrowAsync(() => _manager.EnsureNotInUseAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task EnsureNotInUseAsync_Should_Throw_ProductInUse_When_Product_Is_In_A_Pantry()
        {
            var productId = Guid.NewGuid();
            _pantryItems.Add(new PantryItem(Guid.NewGuid(), Guid.NewGuid(), productId));

            var exception = await Should.ThrowAsync<BusinessException>(
                () => _manager.EnsureNotInUseAsync(productId));

            exception.Code.ShouldBe(TP04DomainErrorCodes.ProductInUse);
        }

        // ---------- Ayudantes ----------

        private Product AddProduct(string barcode)
        {
            var product = new Product(Guid.NewGuid(), barcode, "Producto");
            _products.Add(product);
            return product;
        }

        private static ProductExternalData DataOverTheLimit()
        {
            return new ProductExternalData
            {
                ImageUrl = "https://" + new string('i', ProductConsts.MaxImageUrlLength),
                IngredientsText = new string('t', ProductConsts.MaxIngredientsTextLength + 1),
                AllergenTags = new List<string> { new('a', ProductConsts.MaxAllergenTagsLength + 1) }
            };
        }
    }
}
