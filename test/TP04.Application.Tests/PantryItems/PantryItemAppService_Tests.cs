using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using TP04.Products;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Users;
using Volo.Abp.Validation;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// TP10: pruebas de aplicación de la despensa (RF-10 / RF-11).
    ///
    /// El usuario actual es el de FakeCurrentPrincipalAccessor (admin de prueba). Los
    /// ítems "ajenos" se insertan directo con el repositorio y otro OwnerId.
    ///
    /// Importante: estas pruebas usan AlwaysAllowAuthorizationService, así que NO
    /// comprueban [Authorize] ni el acceso HTTP (401). Eso lo cubren
    /// AppServiceAuthorization_Tests (atributos) y la matriz manual de Swagger del PR.
    /// Sí comprueban el control de propietario, que es lógica del propio servicio.
    /// </summary>
    public abstract class PantryItemAppService_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
        where TStartupModule : IAbpModule
    {
        private static readonly Guid OtherUserId = new Guid("9b1f6a3c-4d2e-4f7a-8c5b-1e2d3f4a5b6c");

        private readonly IPantryItemAppService _pantryItemAppService;
        private readonly IRepository<PantryItem, Guid> _pantryItemRepository;
        private readonly IRepository<Product, Guid> _productRepository;
        private readonly ProductManager _productManager;
        private readonly ICurrentUser _currentUser;

        private int _nextBarcode = 1;

        protected PantryItemAppService_Tests()
        {
            _pantryItemAppService = GetRequiredService<IPantryItemAppService>();
            _pantryItemRepository = GetRequiredService<IRepository<PantryItem, Guid>>();
            _productRepository = GetRequiredService<IRepository<Product, Guid>>();
            _productManager = GetRequiredService<ProductManager>();
            _currentUser = GetRequiredService<ICurrentUser>();
        }

        // ---------------------------------------------------------------------
        // Alta (RF-10) y listado (RF-11)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task Create_Should_Assign_Current_User_And_Return_Product_Name()
        {
            var product = await CreateProductAsync("Leche");

            var created = await _pantryItemAppService.CreateAsync(new CreatePantryItemDto
            {
                ProductId = product.Id,
                Quantity = 2,
                Unit = "l",
                ExpirationDate = new DateOnly(2026, 12, 1)
            });

            created.ProductName.ShouldBe("Leche");
            created.Quantity.ShouldBe(2m);
            created.Unit.ShouldBe("l");
            created.Status.ShouldBe(PantryItemStatus.Active);

            var stored = await _pantryItemRepository.GetAsync(created.Id);
            stored.OwnerId.ShouldBe(CurrentUserId);
        }

        [Fact]
        public async Task Create_With_Unknown_Product_Should_Throw_Not_Found()
        {
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.CreateAsync(new CreatePantryItemDto { ProductId = Guid.NewGuid() }));
        }

        [Fact]
        public async Task GetList_Should_Return_Only_Current_User_Items()
        {
            var mine = await CreateItemAsync(CurrentUserId, "Arroz");
            await CreateItemAsync(OtherUserId, "Producto ajeno");

            var result = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            result.TotalCount.ShouldBe(1);
            result.Items.Count.ShouldBe(1);
            result.Items[0].Id.ShouldBe(mine.Id);
            result.Items[0].ProductName.ShouldBe("Arroz");
        }

        [Fact]
        public async Task GetList_Should_Return_Null_For_Missing_Data()
        {
            // RF-09: lo que no se cargó llega en null; el servidor no inventa valores.
            await CreateItemAsync(CurrentUserId, "Sal");

            var result = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            var item = result.Items.Single();
            item.Quantity.ShouldBeNull();
            item.Unit.ShouldBeNull();
            item.ExpirationDate.ShouldBeNull();
        }

        [Fact]
        public async Task GetList_Should_Be_Paged()
        {
            await CreateItemAsync(CurrentUserId, "A", new DateOnly(2026, 12, 1));
            await CreateItemAsync(CurrentUserId, "B", new DateOnly(2026, 12, 2));
            await CreateItemAsync(CurrentUserId, "C", new DateOnly(2026, 12, 3));

            var firstPage = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto
            {
                SkipCount = 0,
                MaxResultCount = 2
            });
            var secondPage = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto
            {
                SkipCount = 2,
                MaxResultCount = 2
            });

            firstPage.TotalCount.ShouldBe(3);
            firstPage.Items.Select(i => i.ProductName).ShouldBe(new[] { "A", "B" });
            secondPage.Items.Select(i => i.ProductName).ShouldBe(new[] { "C" });
        }

        [Fact]
        public async Task GetList_Default_Order_Should_Put_Items_Without_Date_Last()
        {
            await CreateItemAsync(CurrentUserId, "Sin fecha");
            await CreateItemAsync(CurrentUserId, "Vence después", new DateOnly(2026, 12, 20));
            await CreateItemAsync(CurrentUserId, "Vence antes", new DateOnly(2026, 12, 5));

            var result = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            result.Items.Select(i => i.ProductName)
                .ShouldBe(new[] { "Vence antes", "Vence después", "Sin fecha" });
        }

        [Fact]
        public async Task GetList_Should_Filter_By_Status()
        {
            await CreateItemAsync(CurrentUserId, "Activo");
            await CreateItemAsync(CurrentUserId, "Consumido", consumed: true);

            var active = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto
            {
                Status = PantryItemStatus.Active
            });
            var consumed = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto
            {
                Status = PantryItemStatus.Consumed
            });
            var all = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            active.Items.Single().ProductName.ShouldBe("Activo");
            consumed.Items.Single().ProductName.ShouldBe("Consumido");
            all.TotalCount.ShouldBe(2);
        }

        // ---------------------------------------------------------------------
        // Edición (RF-11) y validación en servidor
        // ---------------------------------------------------------------------

        [Fact]
        public async Task Update_Should_Change_Quantity_Unit_And_Date()
        {
            var item = await CreateItemAsync(CurrentUserId, "Yogur");

            var updated = await _pantryItemAppService.UpdateAsync(item.Id, new UpdatePantryItemDto
            {
                Quantity = 4,
                Unit = "unidades",
                ExpirationDate = new DateOnly(2026, 11, 20)
            });

            updated.Quantity.ShouldBe(4m);
            updated.Unit.ShouldBe("unidades");
            updated.ExpirationDate.ShouldBe(new DateOnly(2026, 11, 20));

            var stored = await _pantryItemRepository.GetAsync(item.Id);
            stored.Quantity.ShouldBe(4m);
            stored.Unit.ShouldBe("unidades");
            stored.ExpirationDate.ShouldBe(new DateOnly(2026, 11, 20));
        }

        [Fact]
        public async Task Update_With_Negative_Quantity_Should_Fail_Validation()
        {
            var item = await CreateItemAsync(CurrentUserId, "Queso");

            await Should.ThrowAsync<AbpValidationException>(() =>
                _pantryItemAppService.UpdateAsync(item.Id, new UpdatePantryItemDto { Quantity = -1 }));
        }

        [Fact]
        public async Task Update_With_Too_Long_Unit_Should_Fail_Validation()
        {
            var item = await CreateItemAsync(CurrentUserId, "Harina");

            await Should.ThrowAsync<AbpValidationException>(() =>
                _pantryItemAppService.UpdateAsync(item.Id, new UpdatePantryItemDto
                {
                    Unit = new string('x', PantryItemConsts.MaxUnitLength + 1)
                }));
        }

        [Fact]
        public async Task Update_With_Out_Of_Range_Date_Should_Fail_Validation()
        {
            var item = await CreateItemAsync(CurrentUserId, "Aceite");

            await Should.ThrowAsync<AbpValidationException>(() =>
                _pantryItemAppService.UpdateAsync(item.Id, new UpdatePantryItemDto
                {
                    ExpirationDate = new DateOnly(1999, 12, 31)
                }));
        }

        [Fact]
        public async Task Update_Consumed_Item_Should_Throw_Business_Exception()
        {
            var item = await CreateItemAsync(CurrentUserId, "Pan", consumed: true);

            var ex = await Should.ThrowAsync<BusinessException>(() =>
                _pantryItemAppService.UpdateAsync(item.Id, new UpdatePantryItemDto { Quantity = 1 }));

            ex.Code.ShouldBe(TP04DomainErrorCodes.PantryItemAlreadyConsumed);
        }

        // ---------------------------------------------------------------------
        // Nota privada (RF-14)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task UpdateNote_Should_Save_And_Return_The_Note()
        {
            var item = await CreateItemAsync(CurrentUserId, "Mermelada");

            var result = await _pantryItemAppService.UpdateNoteAsync(
                item.Id, new UpdatePantryItemNoteDto { Note = "  Regalo de mi tía  " });

            result.Note.ShouldBe("Regalo de mi tía");
            (await _pantryItemRepository.GetAsync(item.Id)).Note.ShouldBe("Regalo de mi tía");
            (await _pantryItemAppService.GetAsync(item.Id)).Note.ShouldBe("Regalo de mi tía");
        }

        [Fact]
        public async Task UpdateNote_Should_Not_Change_The_Other_Data()
        {
            var item = await CreateItemAsync(CurrentUserId, "Queso", new DateOnly(2026, 12, 1));

            await _pantryItemAppService.UpdateNoteAsync(item.Id, new UpdatePantryItemNoteDto { Note = "Nota" });

            var stored = await _pantryItemRepository.GetAsync(item.Id);
            stored.ExpirationDate.ShouldBe(new DateOnly(2026, 12, 1));
            stored.Status.ShouldBe(PantryItemStatus.Active);
            stored.Quantity.ShouldBeNull();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task UpdateNote_With_Blank_Should_Remove_The_Note(string? blank)
        {
            var item = await CreateItemAsync(CurrentUserId, "Aceite");
            await _pantryItemAppService.UpdateNoteAsync(item.Id, new UpdatePantryItemNoteDto { Note = "Una nota" });

            var result = await _pantryItemAppService.UpdateNoteAsync(
                item.Id, new UpdatePantryItemNoteDto { Note = blank });

            result.Note.ShouldBeNull();
            (await _pantryItemRepository.GetAsync(item.Id)).Note.ShouldBeNull();
        }

        [Fact]
        public async Task UpdateNote_Should_Be_Allowed_On_A_Consumed_Item()
        {
            var item = await CreateItemAsync(CurrentUserId, "Pan", consumed: true);

            var result = await _pantryItemAppService.UpdateNoteAsync(
                item.Id, new UpdatePantryItemNoteDto { Note = "Se usó para la torta" });

            result.Note.ShouldBe("Se usó para la torta");
            result.Status.ShouldBe(PantryItemStatus.Consumed);
        }

        [Fact]
        public async Task UpdateNote_With_The_Max_Length_Should_Be_Accepted()
        {
            var item = await CreateItemAsync(CurrentUserId, "Harina");
            var note = new string('n', PantryItemConsts.MaxNoteLength);

            var result = await _pantryItemAppService.UpdateNoteAsync(
                item.Id, new UpdatePantryItemNoteDto { Note = note });

            result.Note.ShouldBe(note);
        }

        [Fact]
        public async Task UpdateNote_Over_The_Limit_Should_Fail_Validation_And_Keep_The_Previous_Note()
        {
            var item = await CreateItemAsync(CurrentUserId, "Azúcar");
            await _pantryItemAppService.UpdateNoteAsync(
                item.Id, new UpdatePantryItemNoteDto { Note = "Nota original" });

            await Should.ThrowAsync<AbpValidationException>(() =>
                _pantryItemAppService.UpdateNoteAsync(item.Id, new UpdatePantryItemNoteDto
                {
                    Note = new string('n', PantryItemConsts.MaxNoteLength + 1)
                }));

            (await _pantryItemRepository.GetAsync(item.Id)).Note.ShouldBe("Nota original");
        }

        [Fact]
        public async Task GetList_Should_Return_The_Note_Only_For_Own_Items()
        {
            var own = await CreateItemAsync(CurrentUserId, "Propio");
            own.SetNote("Mi nota");
            await _pantryItemRepository.UpdateAsync(own, autoSave: true);

            var foreign = await CreateItemAsync(OtherUserId, "Ajeno");
            foreign.SetNote("Nota ajena");
            await _pantryItemRepository.UpdateAsync(foreign, autoSave: true);

            var result = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            result.TotalCount.ShouldBe(1);
            result.Items.ShouldHaveSingleItem().Note.ShouldBe("Mi nota");
        }

        [Fact]
        public async Task Other_User_Note_Should_Not_Be_Read_Or_Modified()
        {
            var foreign = await CreateItemAsync(OtherUserId, "Ajeno");
            foreign.SetNote("Nota ajena");
            await _pantryItemRepository.UpdateAsync(foreign, autoSave: true);

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.GetAsync(foreign.Id));

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.UpdateNoteAsync(foreign.Id, new UpdatePantryItemNoteDto { Note = "Pisada" }));

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.UpdateNoteAsync(foreign.Id, new UpdatePantryItemNoteDto { Note = null }));

            // La nota ajena sigue intacta.
            (await _pantryItemRepository.GetAsync(foreign.Id)).Note.ShouldBe("Nota ajena");
        }

        [Fact]
        public async Task UpdateNote_On_Unknown_Item_Should_Throw_Not_Found()
        {
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.UpdateNoteAsync(Guid.NewGuid(), new UpdatePantryItemNoteDto { Note = "x" }));
        }

        // ---------------------------------------------------------------------
        // Consumo (regla de negocio 6) y eliminación
        // ---------------------------------------------------------------------

        [Fact]
        public async Task MarkAsConsumed_Should_Keep_Item_As_History()
        {
            var item = await CreateItemAsync(CurrentUserId, "Manteca", new DateOnly(2026, 11, 10));

            var result = await _pantryItemAppService.MarkAsConsumedAsync(item.Id);

            result.Status.ShouldBe(PantryItemStatus.Consumed);
            var stored = await _pantryItemRepository.FindAsync(item.Id);
            stored.ShouldNotBeNull(); // no se elimina automáticamente
            stored!.Status.ShouldBe(PantryItemStatus.Consumed);
        }

        [Fact]
        public async Task Delete_Should_Remove_Item()
        {
            var item = await CreateItemAsync(CurrentUserId, "Jamón");

            await _pantryItemAppService.DeleteAsync(item.Id);

            (await _pantryItemRepository.FindAsync(item.Id)).ShouldBeNull();
        }

        // ---------------------------------------------------------------------
        // Ítem de otro usuario: no se lee ni se modifica (404 en todas)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task Other_User_Item_Should_Not_Be_Read()
        {
            var foreign = await CreateItemAsync(OtherUserId, "Ajeno");

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.GetAsync(foreign.Id));
        }

        [Fact]
        public async Task Other_User_Item_Should_Not_Be_Modified_Consumed_Or_Deleted()
        {
            var foreign = await CreateItemAsync(OtherUserId, "Ajeno", new DateOnly(2026, 12, 1));

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.UpdateAsync(foreign.Id, new UpdatePantryItemDto { Quantity = 99 }));

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.MarkAsConsumedAsync(foreign.Id));

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.DeleteAsync(foreign.Id));

            // El ítem ajeno sigue intacto.
            var stored = await _pantryItemRepository.GetAsync(foreign.Id);
            stored.Quantity.ShouldBeNull();
            stored.Status.ShouldBe(PantryItemStatus.Active);
            stored.ExpirationDate.ShouldBe(new DateOnly(2026, 12, 1));
        }

        [Fact]
        public async Task Unknown_Item_Should_Throw_Not_Found()
        {
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                _pantryItemAppService.GetAsync(Guid.NewGuid()));
        }

        // ---------------------------------------------------------------------
        // Estado de vencimiento (RF-13)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetList_Should_Return_Expiration_State_For_Each_Item()
        {
            var today = GetToday();
            var threshold = ExpirationWarningConsts.DefaultThresholdDays;

            await CreateItemAsync(CurrentUserId, "Sin fecha");
            await CreateItemAsync(CurrentUserId, "Lejano", today.AddDays(threshold + 1));
            await CreateItemAsync(CurrentUserId, "Limite", today.AddDays(threshold));
            await CreateItemAsync(CurrentUserId, "Hoy", today);
            await CreateItemAsync(CurrentUserId, "Vencido", today.AddDays(-1));
            await CreateItemAsync(CurrentUserId, "Consumido vencido", today.AddDays(-5), consumed: true);

            var result = await _pantryItemAppService.GetListAsync(new GetPantryItemListDto());

            StateOf(result, "Sin fecha").ShouldBe(PantryItemExpirationState.NoDate);
            StateOf(result, "Lejano").ShouldBe(PantryItemExpirationState.Ok);
            StateOf(result, "Limite").ShouldBe(PantryItemExpirationState.ExpiringSoon);
            StateOf(result, "Hoy").ShouldBe(PantryItemExpirationState.ExpiringSoon);
            StateOf(result, "Vencido").ShouldBe(PantryItemExpirationState.Expired);
            StateOf(result, "Consumido vencido").ShouldBe(PantryItemExpirationState.Ok);
        }

        [Fact]
        public async Task Create_Should_Return_ExpiringSoon_State_When_Item_Expires_Tomorrow()
        {
            var product = await CreateProductAsync("Yogur");

            var created = await _pantryItemAppService.CreateAsync(new CreatePantryItemDto
            {
                ProductId = product.Id,
                ExpirationDate = GetToday().AddDays(1)
            });

            created.ExpirationState.ShouldBe(PantryItemExpirationState.ExpiringSoon);
        }

        [Fact]
        public async Task MarkAsConsumed_Should_Return_Ok_State_Even_If_Item_Was_About_To_Expire()
        {
            var item = await CreateItemAsync(CurrentUserId, "Queso", GetToday().AddDays(1));

            var consumed = await _pantryItemAppService.MarkAsConsumedAsync(item.Id);

            consumed.ExpirationState.ShouldBe(PantryItemExpirationState.Ok);
        }

        // ---------------------------------------------------------------------
        // Ayudas
        // ---------------------------------------------------------------------

        // "Hoy" con el mismo criterio que el servicio y el worker (fecha de Argentina).
        private static DateOnly GetToday()
        {
            return ExpirationCalendar.GetToday(DateTime.UtcNow, ExpirationWarningConsts.DefaultTimeZoneId);
        }

        private static PantryItemExpirationState StateOf(PagedResultDto<PantryItemDto> result, string productName)
        {
            return result.Items.Single(i => i.ProductName == productName).ExpirationState;
        }

        private Guid CurrentUserId => _currentUser.GetId();

        private async Task<Product> CreateProductAsync(string name)
        {
            var barcode = (7790000010000 + _nextBarcode++).ToString();
            var product = await _productManager.CreateAsync(barcode, name);
            return await _productRepository.InsertAsync(product, autoSave: true);
        }

        private async Task<PantryItem> CreateItemAsync(
            Guid ownerId,
            string productName,
            DateOnly? expirationDate = null,
            bool consumed = false)
        {
            var product = await CreateProductAsync(productName);

            var item = new PantryItem(Guid.NewGuid(), ownerId, product.Id, expirationDate);
            if (consumed)
            {
                item.MarkAsConsumed();
            }

            return await _pantryItemRepository.InsertAsync(item, autoSave: true);
        }
    }
}
