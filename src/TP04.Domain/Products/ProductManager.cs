using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TP04.PantryItems;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace TP04.Products
{
    /// <summary>
    /// <<DomainService>>
    /// Regla de negocio 4 / Invariante 4: no puede haber dos productos con el mismo
    /// código de barras. El criterio de aceptación de RF-08 pide explícitamente
    /// evitar duplicados para el mismo código de barras.
    ///
    /// Esta regla necesita consultar el repositorio (¿ya existe ese barcode?), y un
    /// Aggregate Root no debería depender de un repositorio. Por eso es un Domain
    /// Service: coordina una regla que no pertenece a un único Aggregate.
    ///
    /// TP final: también la regla "no se puede borrar un producto en uso", que
    /// consulta otro Aggregate (PantryItem).
    /// </summary>
    public class ProductManager : DomainService
    {
        private readonly IRepository<Product, Guid> _productRepository;
        private readonly IRepository<PantryItem, Guid> _pantryItemRepository;

        public ProductManager(
            IRepository<Product, Guid> productRepository,
            IRepository<PantryItem, Guid> pantryItemRepository)
        {
            _productRepository = productRepository;
            _pantryItemRepository = pantryItemRepository;
        }

        public async Task<Product> CreateAsync(string barcode, string name, string? brand = null)
        {
            // Se normaliza ANTES de chequear unicidad: si no, "  123  " y "123" pasan
            // el chequeo como distintos y el duplicado lo termina rechazando el índice
            // único de la base con una excepción de infraestructura (500) en lugar de
            // esta BusinessException.
            var normalizedBarcode = Product.NormalizeBarcode(barcode);

            await CheckBarcodeIsUniqueAsync(normalizedBarcode);

            return new Product(
                GuidGenerator.Create(),
                normalizedBarcode,
                name,
                brand
            );
        }

        /// <summary>
        /// TP06: modifica un producto existente. El barcode es editable para poder
        /// corregir errores de carga sin borrar el producto (cuando exista la
        /// despensa, los PantryItem lo referencian por Id y el borrado deja de ser
        /// una opción). Si el barcode cambia, se vuelve a verificar la unicidad
        /// excluyendo al propio producto.
        ///
        /// Todas las verificaciones ocurren antes de modificar la entidad: una
        /// entrada inválida o un barcode duplicado no dejan cambios parciales.
        /// </summary>
        public async Task UpdateAsync(Product product, string barcode, string name, string? brand)
        {
            Check.NotNull(product, nameof(product));

            var normalizedBarcode = Product.NormalizeBarcode(barcode);

            if (normalizedBarcode != product.Barcode)
            {
                await CheckBarcodeIsUniqueAsync(normalizedBarcode, product.Id);
            }

            product.Update(normalizedBarcode, name, brand);
        }

        /// <summary>
        /// RF-08: guarda un producto de Open Food Facts en el catálogo interno sin
        /// duplicar el código de barras (regla de negocio 4).
        ///
        ///   - Si ya existe un producto con ese código: se actualizan solo sus datos
        ///     externos. Nombre y marca se conservan porque pueden haber sido corregidos
        ///     a mano (TP06).
        ///   - Si no existe: se crea. Si el proveedor no informa el nombre, se usa el
        ///     código de barras como nombre visible (Name es obligatorio y no se inventa
        ///     un nombre, RF-09).
        ///
        /// Decisión del grupo: si el proveedor manda un nombre, una marca o categorías más
        /// largos que los límites de <see cref="ProductConsts"/>, se recortan en vez de
        /// fallar con ArgumentException (que la API devolvería como HTTP 500). El nombre
        /// recortado termina en "…" y las categorías se recortan por categoría entera.
        ///
        /// Los ingredientes, los alérgenos y la URL de la imagen que superan su límite NO se
        /// recortan: un dato cortado haría que la advertencia de preferencias (RF-12) diga
        /// "sin coincidencias" por error. Se tratan como no informados (null), igual que el
        /// Nutri-Score o el NOVA inválidos: el producto se guarda igual y la advertencia da
        /// "no verificable" (regla de negocio 2). Si el producto ya estaba guardado, el dato
        /// fuera de límite no pisa al que ya tenía.
        ///
        /// Como CreateAsync, no inserta ni actualiza en el repositorio: lo hace quien
        /// llama, según <see cref="ExternalProductSaveResult.AlreadyExisted"/>. El índice
        /// único de la base sigue de respaldo si dos usuarios guardan el mismo código a
        /// la vez.
        /// </summary>
        public async Task<ExternalProductSaveResult> SaveFromExternalAsync(
            string barcode,
            string? name,
            string? brand,
            ProductExternalData externalData)
        {
            Check.NotNull(externalData, nameof(externalData));

            // Se normaliza antes de buscar, igual que en CreateAsync: "  123  " y "123"
            // son el mismo producto.
            var normalizedBarcode = Product.NormalizeBarcode(barcode);

            var existing = await _productRepository.FindAsync(p => p.Barcode == normalizedBarcode);

            var fittedData = WithFittedData(externalData, existing);

            if (existing != null)
            {
                existing.UpdateExternalData(fittedData, DateTime.UtcNow);
                return new ExternalProductSaveResult(existing, alreadyExisted: true);
            }

            var visibleName = FitName(string.IsNullOrWhiteSpace(name) ? normalizedBarcode : name);

            var product = new Product(GuidGenerator.Create(), normalizedBarcode, visibleName, FitBrand(brand));
            product.UpdateExternalData(fittedData, DateTime.UtcNow);

            return new ExternalProductSaveResult(product, alreadyExisted: false);
        }

        /// <summary>
        /// TP final (RF-08): un producto que está en alguna despensa no se puede borrar.
        ///
        /// La base ya lo impide (FK Restrict entre PantryItems y Products), pero ese
        /// rechazo llega como un error de base de datos y la API responde 500. Con esta
        /// verificación previa el usuario recibe un error de negocio claro.
        ///
        /// Cuentan también los ítems consumidos: son historial y no se borran solos
        /// (regla de negocio 6), así que siguen referenciando al producto.
        /// </summary>
        public async Task EnsureNotInUseAsync(Guid productId)
        {
            // Se cuenta en vez de usar FindAsync(condición): FindAsync espera un único
            // resultado y falla si el producto está en varias despensas.
            var itemQuery = await _pantryItemRepository.GetQueryableAsync();
            var itemsUsingProduct = await AsyncExecuter.CountAsync(
                itemQuery.Where(i => i.ProductId == productId));

            if (itemsUsingProduct > 0)
            {
                throw new BusinessException(TP04DomainErrorCodes.ProductInUse);
            }
        }

        private const string Ellipsis = "…";

        /// <summary>Nombre recortado a <see cref="ProductConsts.MaxNameLength"/>, con "…" si se cortó.</summary>
        private static string FitName(string name)
        {
            var trimmed = name.Trim();

            if (trimmed.Length <= ProductConsts.MaxNameLength)
            {
                return trimmed;
            }

            var cut = CutText(trimmed, ProductConsts.MaxNameLength - Ellipsis.Length);
            return cut.TrimEnd() + Ellipsis;
        }

        /// <summary>Marca recortada a <see cref="ProductConsts.MaxBrandLength"/>; vacía = null.</summary>
        private static string? FitBrand(string? brand)
        {
            if (string.IsNullOrWhiteSpace(brand))
            {
                return null;
            }

            var trimmed = brand.Trim();

            return trimmed.Length <= ProductConsts.MaxBrandLength
                ? trimmed
                : CutText(trimmed, ProductConsts.MaxBrandLength).TrimEnd();
        }

        /// <summary>
        /// Copia los datos externos ajustados a los límites, para que
        /// <see cref="Product.UpdateExternalData"/> no falle por largo. No modifica el
        /// objeto recibido.
        ///
        ///   - Categorías: se recortan por categoría entera (<see cref="FitCategories"/>).
        ///   - Imagen, ingredientes y alérgenos fuera de límite: no se recortan. Con producto
        ///     nuevo quedan en null (no informado); con un producto ya guardado se conserva
        ///     lo que tenía, así un dato defectuoso del proveedor no borra uno válido.
        ///
        /// Todo se resuelve antes de tocar el producto: no queda nada a medias.
        /// </summary>
        private static ProductExternalData WithFittedData(ProductExternalData data, Product? existing)
        {
            return new ProductExternalData
            {
                ImageUrl = Product.ExceedsImageUrlLimit(data.ImageUrl)
                    ? existing?.ImageUrl
                    : data.ImageUrl,
                Categories = FitCategories(data.Categories),
                IngredientsText = Product.ExceedsIngredientsTextLimit(data.IngredientsText)
                    ? existing?.IngredientsText
                    : data.IngredientsText,
                AllergenTags = Product.ExceedsAllergenTagsLimit(data.AllergenTags)
                    ? existing?.GetAllergenTags()
                    : data.AllergenTags,
                NutriScore = data.NutriScore,
                NovaGroup = data.NovaGroup
            };
        }

        /// <summary>
        /// Se queda con las primeras categorías que entran en
        /// <see cref="ProductConsts.MaxCategoriesLength"/> una vez unidas con coma. Se corta
        /// por categoría entera, nunca a mitad de una. Una categoría que por sí sola supera
        /// el límite se descarta.
        /// </summary>
        private static List<string>? FitCategories(List<string>? categories)
        {
            if (categories is null)
            {
                return null;
            }

            var kept = new List<string>();
            var joinedLength = 0;

            foreach (var category in categories)
            {
                var item = category?.Trim();

                if (string.IsNullOrEmpty(item) || item.Length > ProductConsts.MaxCategoriesLength)
                {
                    continue;
                }

                // +1 por la coma que separa de la categoría anterior.
                var added = item.Length + (kept.Count > 0 ? 1 : 0);

                if (joinedLength + added > ProductConsts.MaxCategoriesLength)
                {
                    break;
                }

                kept.Add(item);
                joinedLength += added;
            }

            return kept;
        }

        /// <summary>
        /// Corta el texto a lo sumo en <paramref name="length"/> caracteres sin partir un par
        /// sustituto (por ejemplo, un emoji), que quedaría como texto inválido.
        /// </summary>
        private static string CutText(string text, int length)
        {
            if (length > 0 && length < text.Length && char.IsHighSurrogate(text[length - 1]))
            {
                length--;
            }

            return text.Substring(0, length);
        }

        private async Task CheckBarcodeIsUniqueAsync(string barcode, Guid? excludedProductId = null)
        {
            var existing = await _productRepository.FindAsync(p => p.Barcode == barcode);
            if (existing != null && existing.Id != excludedProductId)
            {
                throw new BusinessException(TP04DomainErrorCodes.ProductDuplicateBarcode)
                    .WithData("Barcode", barcode);
            }
        }
    }
}
