using System;
using System.Linq;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03): reglas de la entidad UserPreference. Son pruebas unitarias
    /// puras: no usan base de datos ni contenedor de ABP.
    /// </summary>
    public class UserPreference_Tests
    {
        private static readonly Guid OwnerId = Guid.NewGuid();

        private static UserPreference NewPreference()
        {
            return new UserPreference(Guid.NewGuid(), OwnerId);
        }

        // ---------------------------------------------------------------------
        // Creación
        // ---------------------------------------------------------------------

        [Fact]
        public void Constructor_Should_Set_Defaults_When_Created()
        {
            var preference = NewPreference();

            preference.OwnerId.ShouldBe(OwnerId);
            preference.ShowAlerts.ShouldBeTrue();
            preference.GetWatchedAllergens().ShouldBeEmpty();
            preference.GetWatchedIngredients().ShouldBeEmpty();
            preference.ProfilePhotoUrl.ShouldBeNull();
        }

        [Fact]
        public void Constructor_Should_Throw_When_Owner_Is_Empty()
        {
            Should.Throw<ArgumentException>(() => new UserPreference(Guid.NewGuid(), Guid.Empty));
        }

        // ---------------------------------------------------------------------
        // Alérgenos
        // ---------------------------------------------------------------------

        [Fact]
        public void Update_Should_Normalize_Allergens_And_Keep_Catalog_Order_When_Valid()
        {
            var preference = NewPreference();

            preference.Update(new[] { " EN:MILK ", "en:gluten", "", "   " }, null, true);

            // Orden del catálogo: gluten está antes que milk.
            preference.GetWatchedAllergens().ShouldBe(new[] { "en:gluten", "en:milk" });
        }

        [Fact]
        public void Update_Should_Remove_Duplicate_Allergens_When_Repeated()
        {
            var preference = NewPreference();

            preference.Update(new[] { "en:milk", "En:Milk", "en:milk " }, null, true);

            preference.GetWatchedAllergens().ShouldBe(new[] { "en:milk" });
        }

        [Fact]
        public void Update_Should_Throw_UnknownAllergen_When_Tag_Is_Not_In_Catalog()
        {
            var preference = NewPreference();

            var exception = Should.Throw<BusinessException>(
                () => preference.Update(new[] { "en:milk", "en:chocolate" }, null, true));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceUnknownAllergen);
            exception.Data["Allergen"].ShouldBe("en:chocolate");
        }

        // ---------------------------------------------------------------------
        // Ingredientes
        // ---------------------------------------------------------------------

        [Fact]
        public void Update_Should_Trim_And_Skip_Empty_Ingredients_When_Saved()
        {
            var preference = NewPreference();

            preference.Update(null, new[] { "  aceite de palma  ", "", "  ", null!, "soja" }, true);

            preference.GetWatchedIngredients().ShouldBe(new[] { "aceite de palma", "soja" });
        }

        [Fact]
        public void Update_Should_Remove_Duplicate_Ingredients_Ignoring_Case_And_Accents_When_Repeated()
        {
            var preference = NewPreference();

            preference.Update(null, new[] { "Maní", "mani", "MANÍ", "Azúcar", "azucar" }, true);

            // Se conserva la primera forma escrita.
            preference.GetWatchedIngredients().ShouldBe(new[] { "Maní", "Azúcar" });
        }

        [Fact]
        public void Update_Should_Keep_Different_Ingredients_When_Only_Enye_Differs()
        {
            var preference = NewPreference();

            preference.Update(null, new[] { "año", "ano" }, true);

            preference.GetWatchedIngredients().Count.ShouldBe(2);
        }

        [Fact]
        public void Update_Should_Throw_InvalidIngredient_When_Ingredient_Contains_Comma()
        {
            var preference = NewPreference();

            var exception = Should.Throw<BusinessException>(
                () => preference.Update(null, new[] { "leche, soja" }, true));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceInvalidIngredient);
        }

        [Fact]
        public void Update_Should_Accept_Ingredient_When_Length_Is_Maximum()
        {
            var preference = NewPreference();
            var ingredient = new string('a', UserPreferenceConsts.MaxIngredientLength);

            preference.Update(null, new[] { ingredient }, true);

            preference.GetWatchedIngredients().ShouldBe(new[] { ingredient });
        }

        [Fact]
        public void Update_Should_Throw_IngredientTooLong_When_Length_Exceeds_Maximum()
        {
            var preference = NewPreference();
            var ingredient = new string('a', UserPreferenceConsts.MaxIngredientLength + 1);

            var exception = Should.Throw<BusinessException>(
                () => preference.Update(null, new[] { ingredient }, true));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceIngredientTooLong);
        }

        [Fact]
        public void Update_Should_Accept_Ingredients_When_Count_Is_Maximum()
        {
            var preference = NewPreference();
            var ingredients = Enumerable.Range(1, UserPreferenceConsts.MaxWatchedIngredients)
                .Select(i => $"ingrediente {i}");

            preference.Update(null, ingredients, true);

            preference.GetWatchedIngredients().Count.ShouldBe(UserPreferenceConsts.MaxWatchedIngredients);
        }

        [Fact]
        public void Update_Should_Throw_TooManyIngredients_When_Count_Exceeds_Maximum()
        {
            var preference = NewPreference();
            var ingredients = Enumerable.Range(1, UserPreferenceConsts.MaxWatchedIngredients + 1)
                .Select(i => $"ingrediente {i}");

            var exception = Should.Throw<BusinessException>(
                () => preference.Update(null, ingredients, true));

            exception.Code.ShouldBe(TP04DomainErrorCodes.UserPreferenceTooManyIngredients);
        }

        [Fact]
        public void Update_Should_Not_Count_Duplicates_When_Checking_Maximum()
        {
            var preference = NewPreference();
            var ingredients = Enumerable.Range(1, UserPreferenceConsts.MaxWatchedIngredients)
                .Select(i => $"ingrediente {i}")
                .Append("INGREDIENTE 1");

            preference.Update(null, ingredients, true);

            preference.GetWatchedIngredients().Count.ShouldBe(UserPreferenceConsts.MaxWatchedIngredients);
        }

        // ---------------------------------------------------------------------
        // Actualización completa
        // ---------------------------------------------------------------------

        [Fact]
        public void Update_Should_Replace_Previous_Values_When_Called_Again()
        {
            var preference = NewPreference();
            preference.Update(new[] { "en:milk" }, new[] { "soja" }, true);

            preference.Update(Array.Empty<string>(), null, false);

            preference.GetWatchedAllergens().ShouldBeEmpty();
            preference.GetWatchedIngredients().ShouldBeEmpty();
            preference.ShowAlerts.ShouldBeFalse();
        }

        [Fact]
        public void Update_Should_Not_Change_Anything_When_A_Value_Is_Invalid()
        {
            var preference = NewPreference();
            preference.Update(new[] { "en:milk" }, new[] { "soja" }, true);

            // Alérgenos válidos pero un ingrediente inválido: no se cambia nada.
            Should.Throw<BusinessException>(
                () => preference.Update(new[] { "en:gluten" }, new[] { "a,b" }, false));

            preference.GetWatchedAllergens().ShouldBe(new[] { "en:milk" });
            preference.GetWatchedIngredients().ShouldBe(new[] { "soja" });
            preference.ShowAlerts.ShouldBeTrue();
        }
    }
}
