using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Shouldly;
using TP04.Allergens;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;
using Volo.Abp.Validation;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03 / HU-01): pruebas de aplicación de las preferencias.
    ///
    /// El usuario actual es el de FakeCurrentPrincipalAccessor (admin de prueba). Para
    /// actuar como otro usuario se usa ICurrentPrincipalAccessor.Change(...).
    ///
    /// Estas pruebas usan AlwaysAllowAuthorizationService: NO comprueban [Authorize].
    /// El rechazo del anónimo lo cubre UserPreferenceAuthorization_Tests (suite Security).
    ///
    /// Las pruebas unitarias con mocks del mismo AppService (CurrentUser y GuidGenerator
    /// simulados con LazyServiceProvider) están en UserPreferenceAppServiceUnit_Tests.
    /// </summary>
    public abstract class UserPreferenceAppService_Tests<TStartupModule> : TP04ApplicationTestBase<TStartupModule>
        where TStartupModule : IAbpModule
    {
        private static readonly Guid OtherUserId = new Guid("3f6c1a2e-8b4d-4e7f-9a5c-2d1e0f3b4a6c");

        private readonly IUserPreferenceAppService _appService;
        private readonly IRepository<UserPreference, Guid> _repository;
        private readonly ICurrentUser _currentUser;
        private readonly ICurrentPrincipalAccessor _principalAccessor;

        protected UserPreferenceAppService_Tests()
        {
            _appService = GetRequiredService<IUserPreferenceAppService>();
            _repository = GetRequiredService<IRepository<UserPreference, Guid>>();
            _currentUser = GetRequiredService<ICurrentUser>();
            _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        }

        // ---------------------------------------------------------------------
        // Lectura
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetMineAsync_Should_Return_Defaults_Without_Creating_When_User_Has_None()
        {
            var result = await _appService.GetMineAsync();

            result.ShowAlerts.ShouldBeTrue();
            result.WatchedAllergens.ShouldBeEmpty();
            result.WatchedIngredients.ShouldBeEmpty();
            (await _repository.GetCountAsync()).ShouldBe(0);
        }

        [Fact]
        public async Task GetMineAsync_Should_Return_Saved_Preferences_When_User_Has_Them()
        {
            await InsertPreferenceAsync(_currentUser.GetId(), new[] { "en:milk" }, new[] { "soja" }, showAlerts: false);

            var result = await _appService.GetMineAsync();

            result.WatchedAllergens.ShouldBe(new[] { "en:milk" });
            result.WatchedIngredients.ShouldBe(new[] { "soja" });
            result.ShowAlerts.ShouldBeFalse();
        }

        [Fact]
        public async Task GetMineAsync_Should_Not_Return_Other_User_Preferences_When_Only_Other_Has_Them()
        {
            await InsertPreferenceAsync(OtherUserId, new[] { "en:gluten" }, new[] { "maní" }, showAlerts: false);

            var result = await _appService.GetMineAsync();

            // Regla de negocio 3: lo del otro usuario no aparece; se ven los valores por defecto.
            result.WatchedAllergens.ShouldBeEmpty();
            result.WatchedIngredients.ShouldBeEmpty();
            result.ShowAlerts.ShouldBeTrue();
        }

        // ---------------------------------------------------------------------
        // Alta y actualización
        // ---------------------------------------------------------------------

        [Fact]
        public async Task UpdateMineAsync_Should_Create_Preferences_For_Current_User_When_None_Exist()
        {
            var result = await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:milk", "en:gluten" },
                WatchedIngredients = new List<string> { "  aceite de palma ", "Maní", "mani" },
                ShowAlerts = false
            });

            result.WatchedAllergens.ShouldBe(new[] { "en:gluten", "en:milk" });
            result.WatchedIngredients.ShouldBe(new[] { "aceite de palma", "Maní" });
            result.ShowAlerts.ShouldBeFalse();

            var stored = (await _repository.GetListAsync()).ShouldHaveSingleItem();
            stored.OwnerId.ShouldBe(_currentUser.GetId()); // el dueño lo decide el servidor
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Update_Existing_Row_When_User_Already_Has_Preferences()
        {
            await InsertPreferenceAsync(_currentUser.GetId(), new[] { "en:milk" }, new[] { "soja" }, showAlerts: true);

            var result = await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:eggs" },
                WatchedIngredients = new List<string>(),
                ShowAlerts = false
            });

            result.WatchedAllergens.ShouldBe(new[] { "en:eggs" });
            result.WatchedIngredients.ShouldBeEmpty();
            result.ShowAlerts.ShouldBeFalse();
            (await _repository.GetCountAsync()).ShouldBe(1); // no se duplica la fila
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Not_Modify_Other_User_Preferences_When_Current_User_Saves()
        {
            await InsertPreferenceAsync(OtherUserId, new[] { "en:gluten" }, new[] { "maní" }, showAlerts: false);

            await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:milk" }
            });

            var other = await _repository.GetAsync(p => p.OwnerId == OtherUserId);
            other.GetWatchedAllergens().ShouldBe(new[] { "en:gluten" });
            other.GetWatchedIngredients().ShouldBe(new[] { "maní" });
            other.ShowAlerts.ShouldBeFalse();
            (await _repository.GetCountAsync()).ShouldBe(2);
        }

        [Fact]
        public async Task GetMineAsync_Should_Return_Each_User_Own_Preferences_When_Both_Saved()
        {
            await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:milk" }
            });

            using (_principalAccessor.Change(UserPrincipal(OtherUserId)))
            {
                await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
                {
                    WatchedAllergens = new List<string> { "en:fish" }
                });

                (await _appService.GetMineAsync()).WatchedAllergens.ShouldBe(new[] { "en:fish" });
            }

            (await _appService.GetMineAsync()).WatchedAllergens.ShouldBe(new[] { "en:milk" });
        }

        // ---------------------------------------------------------------------
        // Validaciones
        // ---------------------------------------------------------------------

        [Fact]
        public async Task UpdateMineAsync_Should_Throw_UnknownAllergen_And_Not_Create_When_Allergen_Is_Not_In_Catalog()
        {
            var exception = await Should.ThrowAsync<BusinessException>(() =>
                _appService.UpdateMineAsync(new UpdateUserPreferenceDto
                {
                    WatchedAllergens = new List<string> { "en:chocolate" }
                }));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceUnknownAllergen);
            (await _repository.GetCountAsync()).ShouldBe(0);
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Throw_BusinessException_When_Ingredient_Is_Too_Long()
        {
            var exception = await Should.ThrowAsync<BusinessException>(() =>
                _appService.UpdateMineAsync(new UpdateUserPreferenceDto
                {
                    WatchedIngredients = new List<string> { new string('a', UserPreferenceConsts.MaxIngredientLength + 1) }
                }));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceIngredientTooLong);
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Fail_Validation_When_Too_Many_Ingredients_Are_Sent()
        {
            await Should.ThrowAsync<AbpValidationException>(() =>
                _appService.UpdateMineAsync(new UpdateUserPreferenceDto
                {
                    WatchedIngredients = Enumerable.Range(1, UserPreferenceConsts.MaxWatchedIngredients + 1)
                        .Select(i => $"ingrediente {i}")
                        .ToList()
                }));
        }

        // ---------------------------------------------------------------------
        // Catálogo
        // ---------------------------------------------------------------------

        [Fact]
        public async Task GetAvailableAllergensAsync_Should_Return_All_Catalog_Tags()
        {
            var result = await _appService.GetAvailableAllergensAsync();

            result.ShouldBe(AllergenCatalog.All);
        }

        // ---------------------------------------------------------------------
        // Foto de perfil (RF-02)
        // ---------------------------------------------------------------------

        private const string PhotoUrl = "https://ejemplo.com/foto.png";

        [Fact]
        public async Task GetMyPhotoAsync_Should_Return_Null_Without_Creating_When_User_Has_No_Row()
        {
            var result = await _appService.GetMyPhotoAsync();

            result.PhotoUrl.ShouldBeNull();
            (await _repository.GetCountAsync()).ShouldBe(0);
        }

        [Fact]
        public async Task GetMyPhotoAsync_Should_Return_Saved_Url_When_User_Has_Photo()
        {
            await InsertPhotoAsync(_currentUser.GetId(), PhotoUrl);

            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBe(PhotoUrl);
        }

        [Fact]
        public async Task GetMyPhotoAsync_Should_Not_Return_Other_User_Photo_When_Only_Other_Has_One()
        {
            await InsertPhotoAsync(OtherUserId, PhotoUrl);

            // Regla de negocio 3: la foto del otro usuario no aparece.
            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBeNull();
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Create_Row_With_Default_Preferences_When_None_Exist()
        {
            var result = await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = "  " + PhotoUrl + " " });

            result.PhotoUrl.ShouldBe(PhotoUrl);

            var stored = (await _repository.GetListAsync()).ShouldHaveSingleItem();
            stored.OwnerId.ShouldBe(_currentUser.GetId()); // el dueño lo decide el servidor
            stored.ProfilePhotoUrl.ShouldBe(PhotoUrl);
            stored.ShowAlerts.ShouldBeTrue();
            stored.GetWatchedAllergens().ShouldBeEmpty();
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Keep_Preferences_When_User_Already_Has_Them()
        {
            await InsertPreferenceAsync(_currentUser.GetId(), new[] { "en:milk" }, new[] { "soja" }, showAlerts: false);

            await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = PhotoUrl });

            var preferences = await _appService.GetMineAsync();
            preferences.WatchedAllergens.ShouldBe(new[] { "en:milk" });
            preferences.WatchedIngredients.ShouldBe(new[] { "soja" });
            preferences.ShowAlerts.ShouldBeFalse();
            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBe(PhotoUrl);
            (await _repository.GetCountAsync()).ShouldBe(1); // no se duplica la fila
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task UpdateMyPhotoAsync_Should_Remove_Photo_When_Url_Is_Empty(string? url)
        {
            await InsertPhotoAsync(_currentUser.GetId(), PhotoUrl);

            var result = await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = url });

            result.PhotoUrl.ShouldBeNull();
            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBeNull();
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Throw_And_Keep_Previous_Photo_When_Url_Is_Invalid()
        {
            await InsertPhotoAsync(_currentUser.GetId(), PhotoUrl);

            var exception = await Should.ThrowAsync<BusinessException>(() =>
                _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = "javascript:alert(1)" }));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceInvalidProfilePhotoUrl);
            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBe(PhotoUrl);
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Throw_And_Not_Create_When_Url_Is_Invalid_And_User_Has_No_Row()
        {
            await Should.ThrowAsync<BusinessException>(() =>
                _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = "foto.png" }));

            (await _repository.GetCountAsync()).ShouldBe(0);
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Fail_Validation_When_Url_Exceeds_Maximum_Length()
        {
            var url = "https://ejemplo.com/" + new string('a', UserPreferenceConsts.MaxProfilePhotoUrlLength);

            await Should.ThrowAsync<AbpValidationException>(() =>
                _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = url }));
        }

        [Fact]
        public async Task UpdateMyPhotoAsync_Should_Not_Modify_Other_User_Photo_When_Current_User_Saves()
        {
            await InsertPhotoAsync(OtherUserId, PhotoUrl);

            await _appService.UpdateMyPhotoAsync(new UpdateProfilePhotoDto { PhotoUrl = "https://ejemplo.com/mia.png" });

            using (_principalAccessor.Change(UserPrincipal(OtherUserId)))
            {
                (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBe(PhotoUrl);
            }

            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBe("https://ejemplo.com/mia.png");
            (await _repository.GetCountAsync()).ShouldBe(2);
        }

        [Fact]
        public async Task UpdateMineAsync_Should_Keep_Photo_When_Preferences_Change()
        {
            await InsertPhotoAsync(_currentUser.GetId(), PhotoUrl);

            await _appService.UpdateMineAsync(new UpdateUserPreferenceDto
            {
                WatchedAllergens = new List<string> { "en:milk" }
            });

            (await _appService.GetMyPhotoAsync()).PhotoUrl.ShouldBe(PhotoUrl);
        }

        // ---------------------------------------------------------------------
        // Ayudas
        // ---------------------------------------------------------------------

        private Task InsertPhotoAsync(Guid ownerId, string url)
        {
            var preference = new UserPreference(Guid.NewGuid(), ownerId);
            preference.SetProfilePhotoUrl(url);
            return _repository.InsertAsync(preference, autoSave: true);
        }

        private Task InsertPreferenceAsync(Guid ownerId, string[] allergens, string[] ingredients, bool showAlerts)
        {
            var preference = new UserPreference(Guid.NewGuid(), ownerId);
            preference.Update(allergens, ingredients, showAlerts);
            return _repository.InsertAsync(preference, autoSave: true);
        }

        private static ClaimsPrincipal UserPrincipal(Guid userId)
        {
            return new ClaimsPrincipal(new ClaimsIdentity(new List<Claim>
            {
                new Claim(AbpClaimTypes.UserId, userId.ToString()),
                new Claim(AbpClaimTypes.UserName, "otro")
            }));
        }
    }
}
