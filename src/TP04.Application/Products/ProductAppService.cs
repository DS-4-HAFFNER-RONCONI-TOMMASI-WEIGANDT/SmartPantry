using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using TP04.ExternalProducts;
using TP04.Permissions;
using TP04.Preferences;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;

namespace TP04.Products
{
    // TP06: migrado del servicio manual de TP05 a CrudAppService.
    //
    // Se sobrescriben solo para aplicar la autorización (la lógica es la del base):
    //   - GetAsync(id)      -> Repository.GetAsync + mapeo a ProductDto (404 si no existe).
    //   - GetListAsync(input) -> filtrado, conteo, ordenamiento dinámico (input.Sorting),
    //                          paginado (SkipCount/MaxResultCount) y mapeo a ProductDto.
    //   - DeleteAsync(id)   -> Repository.DeleteAsync (borrado físico: Product no es ISoftDelete).
    //                          TP final: antes verifica que el producto no esté en uso.
    //
    // Se adaptan (override) porque intervienen reglas del dominio:
    //   - CreateAsync -> la creación pasa por ProductManager (barcode único, normalización).
    //                   El base mapearía CreateProductDto -> Product con ObjectMapper, lo que
    //                   saltearía el Domain Service (y el constructor de Product es internal).
    //   - UpdateAsync -> la modificación pasa por ProductManager.UpdateAsync (unicidad del
    //                   barcode si cambia + validación atómica en Product.Update). El base
    //                   copiaría el DTO sobre la entidad con ObjectMapper, salteando las reglas.
    //   - ApplyDefaultSorting -> orden por nombre cuando el cliente no envía Sorting.
    //
    // TP09 (RF-08): se reemplaza el [AllowAnonymous] temporal de TP05/TP06 por [Authorize].
    // Alcanza con estar autenticado (sin política específica), así el usuario común
    // conserva el guardado de productos. Sin sesión ni token la API responde 401.
    //
    // TP final: el catálogo es compartido. Crear, consultar y listar quedan para
    // cualquier usuario autenticado; editar y borrar exigen TP04.Products.Manage (admin),
    // porque un producto puede estar en la despensa de otros usuarios.
    //
    // TP final (RF-08): SaveFromExternalAsync guarda un producto de Open Food Facts.
    // Consulta al proveedor con ExternalCatalogGateway, nunca con el cliente
    // HTTP directo: la medición y el manejo de fallas quedan en un solo lugar.
    //
    // TP final (RF-12 / HU-04): al guardar, devuelve también la advertencia por las
    // preferencias del usuario actual, calculada con los datos guardados del producto.
    [Authorize]
    public class ProductAppService :
        CrudAppService<
            Product,
            ProductDto,
            Guid,
            PagedAndSortedResultRequestDto,
            CreateProductDto,
            UpdateProductDto>,
        IProductAppService
    {
        private readonly ProductManager _productManager;
        private readonly ExternalCatalogGateway _externalCatalogGateway;
        private readonly PreferenceWarningCalculator _preferenceWarningCalculator;

        public ProductAppService(
            IRepository<Product, Guid> repository,
            ProductManager productManager,
            ExternalCatalogGateway externalCatalogGateway,
            PreferenceWarningCalculator preferenceWarningCalculator)
            : base(repository)
        {
            _productManager = productManager;
            _externalCatalogGateway = externalCatalogGateway;
            _preferenceWarningCalculator = preferenceWarningCalculator;

            // Las aplican CheckUpdatePolicyAsync() (en UpdateAsync) y el DeleteAsync del base.
            UpdatePolicyName = TP04Permissions.Products.Manage;
            DeletePolicyName = TP04Permissions.Products.Manage;
        }

        // GetAsync, GetListAsync y DeleteAsync se sobrescriben llamando a base
        // (DeleteAsync, además, verifica que el producto no esté en uso).
        // Motivo: el interceptor de autorización de ABP busca [Authorize] en el método
        // y en la clase que lo DECLARA. Un método heredado se declara en CrudAppService
        // (sin [Authorize]), así que al llamar al servicio sin pasar por HTTP quedaba
        // abierto a un anónimo. Declarándolos acá se aplica el [Authorize] de esta clase.
        // (Por HTTP ya estaban protegidos por el controlador; lo detectó ProductAuthorization_Tests.)
        public override Task<ProductDto> GetAsync(Guid id)
        {
            return base.GetAsync(id);
        }

        public override Task<PagedResultDto<ProductDto>> GetListAsync(PagedAndSortedResultRequestDto input)
        {
            return base.GetListAsync(input);
        }

        // TP final (RF-08): un producto en uso por alguna despensa no se borra
        // (BusinessException TP04:Product:InUse en lugar del 500 de la FK Restrict).
        // Primero se exige el permiso: así un usuario sin Products.Manage recibe 403
        // y no puede averiguar si el producto está en uso.
        public override async Task DeleteAsync(Guid id)
        {
            await CheckDeletePolicyAsync();

            await _productManager.EnsureNotInUseAsync(id);

            await base.DeleteAsync(id);
        }

        public override async Task<ProductDto> CreateAsync(CreateProductDto input)
        {
            await CheckCreatePolicyAsync();

            var product = await _productManager.CreateAsync(
                input.Barcode,
                input.Name,
                input.Brand
            );

            // autoSave: true fuerza el SaveChanges ahora, para que CreationTime ya
            // esté completo en el DTO que se devuelve.
            await Repository.InsertAsync(product, autoSave: true);

            return await MapToGetOutputDtoAsync(product);
        }

        public override async Task<ProductDto> UpdateAsync(Guid id, UpdateProductDto input)
        {
            await CheckUpdatePolicyAsync();

            // Id inexistente -> EntityNotFoundException (404), igual que en GetAsync.
            var product = await GetEntityByIdAsync(id);

            // Si algo es inválido, ProductManager/Product lanzan la excepción antes de
            // modificar la entidad y la unidad de trabajo no persiste nada.
            await _productManager.UpdateAsync(
                product,
                input.Barcode,
                input.Name,
                input.Brand
            );

            await Repository.UpdateAsync(product, autoSave: true);

            return await MapToGetOutputDtoAsync(product);
        }

        /// <summary>
        /// TP final (RF-08): guarda en el catálogo interno un producto de Open Food Facts.
        ///
        ///   - Found: guarda o actualiza con ProductManager.SaveFromExternalAsync, que
        ///     nunca duplica el código de barras (regla de negocio 4).
        ///   - NotFound, RateLimited o Unavailable: devuelve el estado con Product = null
        ///     y no guarda nada. Es un resultado controlado, sin excepciones.
        ///
        /// La regla de negocio está en el Manager; acá solo se coordina y se mapea.
        /// </summary>
        public virtual async Task<SaveExternalProductResultDto> SaveFromExternalAsync(SaveExternalProductDto input)
        {
            // Mismo permiso que crear a mano: cualquier usuario autenticado (catálogo compartido).
            await CheckCreatePolicyAsync();

            var barcode = input.Barcode.Trim();
            var lookup = await _externalCatalogGateway.GetByBarcodeAsync(barcode);

            if (lookup.Status != ExternalProductLookupStatus.Found)
            {
                return new SaveExternalProductResultDto { Status = lookup.Status };
            }

            // Con Found, el gateway siempre trae el producto.
            var external = lookup.Product!;

            // Se guarda con el código que pidió el usuario: es el que identifica al
            // producto en el catálogo interno.
            var saved = await _productManager.SaveFromExternalAsync(
                barcode,
                external.Name,
                external.Brand,
                new ProductExternalData
                {
                    ImageUrl = external.ImageUrl,
                    Categories = external.Categories,
                    IngredientsText = external.IngredientsText,
                    AllergenTags = external.AllergenTags,
                    NutriScore = external.NutriScore,
                    NovaGroup = external.NovaGroup
                });

            if (saved.AlreadyExisted)
            {
                await Repository.UpdateAsync(saved.Product, autoSave: true);
            }
            else
            {
                await Repository.InsertAsync(saved.Product, autoSave: true);
            }

            return new SaveExternalProductResultDto
            {
                Status = ExternalProductLookupStatus.Found,
                Product = await MapToGetOutputDtoAsync(saved.Product),
                AlreadyExisted = saved.AlreadyExisted,
                // RF-12: con lo que quedó guardado (el Manager puede descartar datos que
                // no entran), no con la respuesta del proveedor.
                PreferenceWarning = await _preferenceWarningCalculator.CalculateForCurrentUserAsync(
                    saved.Product.GetAllergenTags(),
                    saved.Product.IngredientsText)
            };
        }

        protected override IQueryable<Product> ApplyDefaultSorting(IQueryable<Product> query)
        {
            return query.OrderBy(p => p.Name);
        }
    }
}
