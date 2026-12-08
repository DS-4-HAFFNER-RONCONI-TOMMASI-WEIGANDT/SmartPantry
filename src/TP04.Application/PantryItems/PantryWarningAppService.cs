using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using TP04.Products;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace TP04.PantryItems
{
    /// <summary>
    /// HU-04 / RF-15: advertencias activas de la despensa del usuario autenticado.
    ///
    /// Seguridad:
    ///  - [Authorize] en la clase: sin sesión ni token la API responde 401. No pide
    ///    permisos: cualquier usuario autenticado ve SUS advertencias.
    ///  - El propietario sale de ICurrentUser, nunca del cliente (regla de negocio 3).
    ///
    /// Qué devuelve:
    ///  - Sólo advertencias activas de ítems que siguen en la despensa (Active). Si el
    ///    usuario marcó el ítem como consumido, la advertencia deja de verse al instante,
    ///    sin esperar a la próxima ejecución del worker.
    ///  - Hasta ExpirationWarningConsts.MaxListedWarnings, las más recientes primero.
    ///  - Las crea y desactiva el worker (cada 60 minutos por defecto): un cambio de fecha
    ///    puede tardar hasta ese tiempo en reflejarse acá. El estado de cada ítem
    ///    (PantryItemDto.ExpirationState) sí se calcula en el momento.
    /// </summary>
    [Authorize]
    public class PantryWarningAppService : TP04AppService, IPantryWarningAppService
    {
        private readonly IRepository<PantryWarning, Guid> _pantryWarningRepository;
        private readonly IRepository<PantryItem, Guid> _pantryItemRepository;
        private readonly IRepository<Product, Guid> _productRepository;

        public PantryWarningAppService(
            IRepository<PantryWarning, Guid> pantryWarningRepository,
            IRepository<PantryItem, Guid> pantryItemRepository,
            IRepository<Product, Guid> productRepository)
        {
            _pantryWarningRepository = pantryWarningRepository;
            _pantryItemRepository = pantryItemRepository;
            _productRepository = productRepository;
        }

        public virtual async Task<ListResultDto<PantryWarningDto>> GetMyActiveListAsync()
        {
            var ownerId = CurrentUser.GetId();

            var warnings = await _pantryWarningRepository.GetQueryableAsync();
            var items = await _pantryItemRepository.GetQueryableAsync();
            var products = await _productRepository.GetQueryableAsync();

            // Join con el ítem (para ocultar los consumidos) y con el producto (nombre).
            var query =
                from warning in warnings
                join item in items on warning.PantryItemId equals item.Id
                join product in products on item.ProductId equals product.Id
                where warning.OwnerId == ownerId
                      && warning.IsActive
                      && item.Status == PantryItemStatus.Active
                orderby (warning.LastModificationTime ?? warning.CreationTime) descending, product.Name
                select new PantryWarningDto
                {
                    Id = warning.Id,
                    PantryItemId = warning.PantryItemId,
                    ProductName = product.Name,
                    Type = warning.Type,
                    ExpirationDate = warning.ExpirationDate,
                    IsExpired = warning.IsExpired
                };

            var list = await AsyncExecuter.ToListAsync(query.Take(ExpirationWarningConsts.MaxListedWarnings));

            return new ListResultDto<PantryWarningDto>(list);
        }
    }
}
