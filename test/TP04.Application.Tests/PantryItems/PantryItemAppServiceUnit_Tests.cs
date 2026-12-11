using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using TP04.Preferences;
using TP04.Products;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// RF-10 / RF-11 / RF-14: pruebas unitarias de PantryItemAppService. Repositorios,
    /// usuario actual y reloj son mocks de NSubstitute: no se usa base de datos ni se
    /// levanta ABP.
    ///
    /// El listado (GetListAsync) no está acá: la página se lee con
    /// AsyncExecuter.ToListAsync sobre el join, que devuelve un tipo anónimo, y desde la
    /// prueba no se puede simular ToListAsync para ese tipo. Se prueba contra una base
    /// en PantryItemAppService_Tests y en la integración de RF-12.
    ///
    /// RF-12 / HU-04: la advertencia por preferencias usa el PreferenceWarningCalculator
    /// real, con el repositorio de preferencias simulado.
    /// </summary>
    public class PantryItemAppServiceUnit_Tests
    {
        private static readonly Guid UserId = Guid.NewGuid();
        private static readonly Guid ProductId = Guid.NewGuid();

        // Mediodía UTC: en Argentina también es 10/11.
        private static readonly DateOnly Today = new(2026, 11, 10);
        private static readonly DateTime UtcNow = new(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);

        private readonly IRepository<PantryItem, Guid> _itemRepository;
        private readonly IRepository<UserPreference, Guid> _preferenceRepository;
        private readonly Product _product;
        private readonly PantryItemAppService _appService;

        public PantryItemAppServiceUnit_Tests()
        {
            _itemRepository = Substitute.For<IRepository<PantryItem, Guid>>();

            // El constructor de Product es interno del dominio; acá alcanza con un mock.
            _product = Substitute.For<Product>();
            _product.Id.Returns(ProductId);
            _product.Name.Returns("Yerba");
            // Datos guardados que usa la advertencia de RF-12.
            _product.AllergenTags.Returns("en:gluten");
            _product.IngredientsText.Returns("Yerba mate, palo de menta");

            var productRepository = Substitute.For<IRepository<Product, Guid>>();
            productRepository
                .GetAsync(ProductId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(_product);

            // Sin configurar devuelve null: el usuario no tiene preferencias.
            _preferenceRepository = Substitute.For<IRepository<UserPreference, Guid>>();

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.Id.Returns(UserId);

            var clock = Substitute.For<IClock>();
            clock.Now.Returns(UtcNow);

            // ApplicationService pide estos servicios a LazyServiceProvider; en la
            // aplicación lo completa ABP.
            var serviceProvider = Substitute.For<IAbpLazyServiceProvider>();
            serviceProvider.LazyGetRequiredService<ICurrentUser>().Returns(currentUser);
            serviceProvider.LazyGetRequiredService<IClock>().Returns(clock);
            serviceProvider.LazyGetService<IGuidGenerator>(Arg.Any<IGuidGenerator>())
                .Returns(SimpleGuidGenerator.Instance);

            _appService = new PantryItemAppService(
                _itemRepository,
                productRepository,
                Options.Create(new ExpirationWarningOptions()),
                new PreferenceWarningCalculator(_preferenceRepository, currentUser, new PreferenceWarningEvaluator()))
            {
                LazyServiceProvider = serviceProvider
            };
        }

        [Fact]
        public async Task CreateAsync_Should_Insert_Item_Owned_By_Current_User()
        {
            var dto = await _appService.CreateAsync(new CreatePantryItemDto
            {
                ProductId = ProductId,
                Quantity = 2,
                Unit = "kg",
                ExpirationDate = Today
            });

            dto.ProductName.ShouldBe("Yerba");
            dto.Quantity.ShouldBe(2);
            dto.ExpirationState.ShouldBe(PantryItemExpirationState.ExpiringSoon);
            await _itemRepository.Received(1).InsertAsync(
                Arg.Is<PantryItem>(i => i.OwnerId == UserId && i.ProductId == ProductId && i.Unit == "kg"),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task GetAsync_Should_Return_Item_With_Product_And_Expiration_State_When_Owned()
        {
            var item = AddItem(UserId, Today.AddDays(-1));

            var dto = await _appService.GetAsync(item.Id);

            dto.Id.ShouldBe(item.Id);
            dto.ProductName.ShouldBe("Yerba");
            dto.ExpirationState.ShouldBe(PantryItemExpirationState.Expired);
        }

        [Fact]
        public async Task UpdateAsync_Should_Change_And_Save_When_Owned()
        {
            var item = AddItem(UserId);

            var dto = await _appService.UpdateAsync(
                item.Id, new UpdatePantryItemDto { Quantity = 5, Unit = "l", ExpirationDate = Today.AddDays(10) });

            dto.Quantity.ShouldBe(5);
            dto.Unit.ShouldBe("l");
            dto.ExpirationDate.ShouldBe(Today.AddDays(10));
            await ShouldHaveSavedAsync(item);
        }

        [Fact]
        public async Task UpdateNoteAsync_Should_Change_And_Save_When_Owned()
        {
            var item = AddItem(UserId);

            var dto = await _appService.UpdateNoteAsync(
                item.Id, new UpdatePantryItemNoteDto { Note = " abrir primero " });

            dto.Note.ShouldBe("abrir primero");
            await ShouldHaveSavedAsync(item);
        }

        [Fact]
        public async Task MarkAsConsumedAsync_Should_Keep_Item_As_Consumed_When_Owned()
        {
            var item = AddItem(UserId);

            var dto = await _appService.MarkAsConsumedAsync(item.Id);

            dto.Status.ShouldBe(PantryItemStatus.Consumed);
            await ShouldHaveSavedAsync(item);
        }

        [Fact]
        public async Task DeleteAsync_Should_Delete_When_Owned()
        {
            var item = AddItem(UserId);

            await _appService.DeleteAsync(item.Id);

            await _itemRepository.Received(1).DeleteAsync(item, Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        // ---------- Ítem ajeno o inexistente: 404 en todas las operaciones ----------

        [Fact]
        public async Task All_Operations_Should_Throw_EntityNotFound_And_Not_Change_When_Item_Is_Foreign()
        {
            var foreign = AddItem(ownerId: Guid.NewGuid());

            await ShouldAllThrowNotFoundAsync(foreign.Id);

            foreign.Status.ShouldBe(PantryItemStatus.Active);
            foreign.Note.ShouldBeNull();
        }

        [Fact]
        public async Task All_Operations_Should_Throw_EntityNotFound_When_Item_Does_Not_Exist()
        {
            await ShouldAllThrowNotFoundAsync(Guid.NewGuid());
        }

        // ---------- Advertencia por preferencias (RF-12 / HU-04) ----------

        [Fact]
        public async Task CreateAsync_Should_Return_NoPreferences_When_User_Has_No_Preferences()
        {
            var dto = await _appService.CreateAsync(new CreatePantryItemDto { ProductId = ProductId });

            dto.PreferenceWarning.ShouldNotBeNull();
            dto.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            dto.PreferenceWarning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public async Task CreateAsync_Should_Return_Match_With_Saved_Product_Data_When_Product_Has_Watched_Values()
        {
            PreferencesAre(new[] { "en:gluten", "en:milk" }, new[] { "menta" }, showAlerts: false);

            var dto = await _appService.CreateAsync(new CreatePantryItemDto { ProductId = ProductId });

            dto.PreferenceWarning.ShouldNotBeNull();
            dto.PreferenceWarning.Status.ShouldBe(PreferenceCheckStatus.Match);
            dto.PreferenceWarning.MatchedAllergens.ShouldBe(new[] { "en:gluten" });
            dto.PreferenceWarning.MatchedIngredients.ShouldBe(new[] { "menta" });
            dto.PreferenceWarning.ShowAlerts.ShouldBeFalse();
        }

        [Fact]
        public async Task GetAsync_Should_Return_NotVerifiable_When_Product_Has_No_Ingredients_Nor_Allergens()
        {
            _product.AllergenTags.Returns((string?)null);
            _product.IngredientsText.Returns((string?)null);
            PreferencesAre(new[] { "en:milk" }, new[] { "maní" });
            var item = AddItem(UserId);

            var dto = await _appService.GetAsync(item.Id);

            // Regla de negocio 2: sin datos nunca es NoMatch.
            dto.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public async Task GetAsync_Should_Return_NoMatch_When_Data_Is_Available_And_Nothing_Matches()
        {
            PreferencesAre(new[] { "en:milk" }, new[] { "maní" });
            var item = AddItem(UserId);

            var dto = await _appService.GetAsync(item.Id);

            dto.PreferenceWarning!.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
        }

        [Fact]
        public async Task Operations_Should_Load_Preferences_Once_When_Returning_An_Item()
        {
            var item = AddItem(UserId);

            await _appService.MarkAsConsumedAsync(item.Id);

            await _preferenceRepository.Received(1).FindAsync(
                Arg.Any<Expression<Func<UserPreference, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Operations_Should_Not_Load_Preferences_When_Item_Is_Foreign()
        {
            var foreign = AddItem(ownerId: Guid.NewGuid());

            await ShouldAllThrowNotFoundAsync(foreign.Id);

            _preferenceRepository.ReceivedCalls().ShouldBeEmpty();
        }

        // ---------- Ayudantes ----------

        private void PreferencesAre(string[] allergens, string[] ingredients, bool showAlerts = true)
        {
            var preference = new UserPreference(Guid.NewGuid(), UserId);
            preference.Update(allergens, ingredients, showAlerts);

            _preferenceRepository
                .FindAsync(Arg.Any<Expression<Func<UserPreference, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<UserPreference?>(preference));
        }

        private async Task ShouldAllThrowNotFoundAsync(Guid id)
        {
            await Should.ThrowAsync<EntityNotFoundException>(() => _appService.GetAsync(id));
            await Should.ThrowAsync<EntityNotFoundException>(
                () => _appService.UpdateAsync(id, new UpdatePantryItemDto { Quantity = 1 }));
            await Should.ThrowAsync<EntityNotFoundException>(
                () => _appService.UpdateNoteAsync(id, new UpdatePantryItemNoteDto { Note = "nota" }));
            await Should.ThrowAsync<EntityNotFoundException>(() => _appService.MarkAsConsumedAsync(id));
            await Should.ThrowAsync<EntityNotFoundException>(() => _appService.DeleteAsync(id));

            await _itemRepository.DidNotReceive().UpdateAsync(
                Arg.Any<PantryItem>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            await _itemRepository.DidNotReceive().DeleteAsync(
                Arg.Any<PantryItem>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        private PantryItem AddItem(Guid ownerId, DateOnly? expirationDate = null)
        {
            var item = new PantryItem(Guid.NewGuid(), ownerId, ProductId, expirationDate);
            _itemRepository
                .FindAsync(item.Id, Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(item);
            return item;
        }

        private async Task ShouldHaveSavedAsync(PantryItem item)
        {
            await _itemRepository.Received(1).UpdateAsync(
                item, Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }
    }
}
