using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using TP04.Allergens;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Users;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-02 / RF-03 / HU-01): pruebas unitarias de UserPreferenceAppService.
    ///
    /// Sin base de datos ni ABP levantado: el repositorio y el usuario actual son mocks
    /// de NSubstitute. El repositorio responde con una lista en memoria y aplica la
    /// condición recibida (si el servicio buscara por otro dato, la prueba lo detecta).
    /// CurrentUser y GuidGenerator los pide ApplicationService a LazyServiceProvider,
    /// que acá también es un mock (mismo patrón que PantryItemAppServiceUnit_Tests).
    ///
    /// Las mismas operaciones contra una base están en UserPreferenceAppService_Tests.
    /// </summary>
    public class UserPreferenceAppServiceUnit_Tests
    {
        private static readonly Guid UserId = Guid.NewGuid();
        private static readonly Guid OtherUserId = Guid.NewGuid();

        private const string PhotoUrl = "https://ejemplo.com/foto.png";

        // Lo que "hay guardado" en cada prueba.
        private readonly List<UserPreference> _preferences = new();

        private readonly IRepository<UserPreference, Guid> _repository;
        private readonly UserPreferenceAppService _appService;

        public UserPreferenceAppServiceUnit_Tests()
        {
            _repository = Substitute.For<IRepository<UserPreference, Guid>>();
            _repository
                .FindAsync(Arg.Any<Expression<Func<UserPreference, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call => _preferences.SingleOrDefault(call.Arg<Expression<Func<UserPreference, bool>>>().Compile()));

            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.Id.Returns(UserId);

            // ApplicationService pide estos servicios a LazyServiceProvider; en la
            // aplicación lo completa ABP.
            var serviceProvider = Substitute.For<IAbpLazyServiceProvider>();
            serviceProvider.LazyGetRequiredService<ICurrentUser>().Returns(currentUser);
            serviceProvider.LazyGetService<IGuidGenerator>(Arg.Any<IGuidGenerator>())
                .Returns(SimpleGuidGenerator.Instance);

            _appService = new UserPreferenceAppService(_repository)
            {
                LazyServiceProvider = serviceProvider
            };
        }

        // ---------------------------------------------------------------------
        // GetMineAsync
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetMineAsync_Should_Return_Defaults_Without_Inserting_When_User_Has_None()
        {
            var dto = await _appService.GetMineAsync();

            dto.ShowAlerts.ShouldBeTrue();
            dto.WatchedAllergens.ShouldBeEmpty();
            dto.WatchedIngredients.ShouldBeEmpty();
            await _repository.DidNotReceive().InsertAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task GetMineAsync_Should_Return_Saved_Preferences_When_User_Has_Them()
        {
            AddPreference(UserId, new[] { "en:milk" }, new[] { "aceite de palma" }, showAlerts: false);

            var dto = await _appService.GetMineAsync();

            dto.WatchedAllergens.ShouldBe(new[] { "en:milk" });
            dto.WatchedIngredients.ShouldBe(new[] { "aceite de palma" });
            dto.ShowAlerts.ShouldBeFalse();
        }

        [Fact]
        public async Task GetMineAsync_Should_Ignore_Preferences_Of_Other_User_When_Current_User_Has_None()
        {
            AddPreference(OtherUserId, new[] { "en:milk" }, null, showAlerts: false);

            var dto = await _appService.GetMineAsync();

            // Regla de negocio 3: no ve las preferencias de otro usuario.
            dto.WatchedAllergens.ShouldBeEmpty();
            dto.ShowAlerts.ShouldBeTrue();
        }

        // ---------------------------------------------------------------------
        // UpdateMineAsync
        // ---------------------------------------------------------------------

        [Fact]
        public async Task UpdateMineAsync_Should_Insert_Preferences_Owned_By_Current_User_When_User_Has_None()
        {
            var dto = await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:gluten", "en:milk" },
                WatchedIngredients = new List<string> { " Maní ", "mani" },
                ShowAlerts = false
            });

            // La entidad normaliza: orden del catálogo y duplicados sin acentos fuera.
            dto.WatchedAllergens.ShouldBe(new[] { "en:gluten", "en:milk" });
            dto.WatchedIngredients.ShouldBe(new[] { "Maní" });
            dto.ShowAlerts.ShouldBeFalse();
            await _repository.Received(1).InsertAsync(
                Arg.Is<UserPreference>(p => p.OwnerId == UserId && !p.ShowAlerts), true, Arg.Any<CancellationToken>());
            await _repository.DidNotReceive().UpdateAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Update_Existing_Preferences_When_User_Has_Them()
        {
            var existing = AddPreference(UserId, new[] { "en:milk" }, null, showAlerts: true);

            var dto = await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:peanuts" },
                WatchedIngredients = new List<string>(),
                ShowAlerts = true
            });

            dto.WatchedAllergens.ShouldBe(new[] { "en:peanuts" });
            existing.GetWatchedAllergens().ShouldBe(new[] { "en:peanuts" });
            await _repository.Received(1).UpdateAsync(existing, true, Arg.Any<CancellationToken>());
            await _repository.DidNotReceive().InsertAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Not_Touch_Other_User_Preferences_When_Current_User_Has_None()
        {
            var foreign = AddPreference(OtherUserId, new[] { "en:milk" }, null, showAlerts: true);

            await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:fish" },
                ShowAlerts = true
            });

            // Se crea la fila del usuario actual; la del otro no cambia.
            foreign.GetWatchedAllergens().ShouldBe(new[] { "en:milk" });
            await _repository.Received(1).InsertAsync(
                Arg.Is<UserPreference>(p => p.OwnerId == UserId), true, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Throw_And_Not_Save_When_Allergen_Is_Unknown()
        {
            var existing = AddPreference(UserId, new[] { "en:milk" }, null, showAlerts: true);

            var exception = await Should.ThrowAsync<BusinessException>(() => _appService.UpdateMineAsync(
                new UpdateUserPreferenceDto { WatchedAllergens = new List<string> { "en:kiwi" }, ShowAlerts = true }));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceUnknownAllergen);
            existing.GetWatchedAllergens().ShouldBe(new[] { "en:milk" });
            await _repository.DidNotReceive().UpdateAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Throw_And_Not_Insert_When_First_Preferences_Are_Invalid()
        {
            await Should.ThrowAsync<BusinessException>(() => _appService.UpdateMineAsync(
                new UpdateUserPreferenceDto { WatchedIngredients = new List<string> { "maní, nueces" }, ShowAlerts = true }));

            await _repository.DidNotReceive().InsertAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        // ---------------------------------------------------------------------
        // GetAvailableAllergensAsync
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetAvailableAllergensAsync_Should_Return_The_Catalog_When_Called()
        {
            var allergens = await _appService.GetAvailableAllergensAsync();

            allergens.ShouldBe(AllergenCatalog.All);
            _repository.ReceivedCalls().ShouldBeEmpty();
        }

        // ---------------------------------------------------------------------
        // GetMyPhotoAsync / UpdateMyPhotoAsync (RF-02)
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetMyPhotoAsync_Should_Return_Null_When_User_Has_No_Preferences()
        {
            var photo = await _appService.GetMyPhotoAsync();

            photo.PhotoUrl.ShouldBeNull();
        }

        [Fact]
        public async Task GetMyPhotoAsync_Should_Return_Saved_Url_When_User_Has_A_Photo()
        {
            var mine = AddPreference(UserId, null, null, showAlerts: true);
            mine.SetProfilePhotoUrl(PhotoUrl);
            var foreign = AddPreference(OtherUserId, null, null, showAlerts: true);
            foreign.SetProfilePhotoUrl("https://ejemplo.com/otra.png");

            var photo = await _appService.GetMyPhotoAsync();

            photo.PhotoUrl.ShouldBe(PhotoUrl);
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Insert_Row_With_Photo_And_Default_Preferences_When_User_Has_None()
        {
            var photo = await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = " " + PhotoUrl + " " });

            photo.PhotoUrl.ShouldBe(PhotoUrl);
            await _repository.Received(1).InsertAsync(
                Arg.Is<UserPreference>(p => p.OwnerId == UserId && p.ProfilePhotoUrl == PhotoUrl && p.ShowAlerts),
                true,
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Update_Existing_Row_When_User_Has_Preferences()
        {
            var existing = AddPreference(UserId, new[] { "en:milk" }, null, showAlerts: true);

            var photo = await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = PhotoUrl });

            photo.PhotoUrl.ShouldBe(PhotoUrl);
            existing.ProfilePhotoUrl.ShouldBe(PhotoUrl);
            // La foto no cambia las preferencias.
            existing.GetWatchedAllergens().ShouldBe(new[] { "en:milk" });
            await _repository.Received(1).UpdateAsync(existing, true, Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public async Task UpdateMyPhotoAsync_Should_Remove_Photo_When_Url_Is_Empty(string? url)
        {
            var existing = AddPreference(UserId, null, null, showAlerts: true);
            existing.SetProfilePhotoUrl(PhotoUrl);

            var photo = await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = url });

            photo.PhotoUrl.ShouldBeNull();
            existing.ProfilePhotoUrl.ShouldBeNull();
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Throw_And_Keep_Photo_When_Url_Is_Not_Http()
        {
            var existing = AddPreference(UserId, null, null, showAlerts: true);
            existing.SetProfilePhotoUrl(PhotoUrl);

            var exception = await Should.ThrowAsync<BusinessException>(() =>
                _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = "javascript:alert(1)" }));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceInvalidProfilePhotoUrl);
            existing.ProfilePhotoUrl.ShouldBe(PhotoUrl);
            await _repository.DidNotReceive().UpdateAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Throw_And_Not_Insert_When_Url_Is_Too_Long()
        {
            var longUrl = "https://ejemplo.com/" + new string('a', UserPreferenceConsts.MaxProfilePhotoUrlLength);

            var exception = await Should.ThrowAsync<BusinessException>(() =>
                _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = longUrl }));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceProfilePhotoUrlTooLong);
            await _repository.DidNotReceive().InsertAsync(
                Arg.Any<UserPreference>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        // ---------------------------------------------------------------------

        private UserPreference AddPreference(
            Guid ownerId,
            IEnumerable<string>? allergens,
            IEnumerable<string>? ingredients,
            bool showAlerts)
        {
            var preference = new UserPreference(Guid.NewGuid(), ownerId);
            preference.Update(allergens, ingredients, showAlerts);
            _preferences.Add(preference);
            return preference;
        }
    }
}
