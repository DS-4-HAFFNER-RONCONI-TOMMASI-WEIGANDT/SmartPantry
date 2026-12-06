using System.Collections.Generic;
using Shouldly;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12 / regla de negocio 2): regla de advertencias por preferencias.
    /// Son pruebas unitarias puras: el evaluador no tiene dependencias y se crea con new.
    /// </summary>
    public class PreferenceWarningEvaluator_Tests
    {
        private readonly PreferenceWarningEvaluator _evaluator = new();

        private static List<string> List(params string[] values) => new(values);

        private static readonly List<string> None = new();

        // ---------------------------------------------------------------------
        // NoPreferences
        // ---------------------------------------------------------------------

        [Fact]
        public void Evaluate_Should_Return_NoPreferences_When_Lists_Are_Null()
        {
            var result = _evaluator.Evaluate(null, null, List("en:milk"), "leche");

            result.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            result.MatchedAllergens.ShouldBeEmpty();
            result.MatchedIngredients.ShouldBeEmpty();
        }

        [Fact]
        public void Evaluate_Should_Return_NoPreferences_When_Lists_Have_Only_Blanks()
        {
            var result = _evaluator.Evaluate(List("", "  "), List(" ", "---"), List("en:milk"), "leche");

            result.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
        }

        [Fact]
        public void Evaluate_Should_Return_NoPreferences_When_Product_Has_No_Data()
        {
            // Sin preferencias no hay nada que verificar: no es NotVerifiable.
            var result = _evaluator.Evaluate(None, None, null, null);

            result.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
        }

        // ---------------------------------------------------------------------
        // Match por alérgeno
        // ---------------------------------------------------------------------

        [Fact]
        public void Evaluate_Should_Return_Match_When_Watched_Allergen_Is_In_Tags()
        {
            var result = _evaluator.Evaluate(List("en:milk"), None, List("en:gluten", "en:milk"), "harina, leche");

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedAllergens.ShouldBe(new[] { "en:milk" });
            result.MatchedIngredients.ShouldBeEmpty();
        }

        [Fact]
        public void Evaluate_Should_Ignore_Case_And_Spaces_When_Comparing_Allergens()
        {
            var result = _evaluator.Evaluate(List(" EN:Milk "), None, List("  en:MILK"), null);

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedAllergens.ShouldBe(new[] { "EN:Milk" });
        }

        [Fact]
        public void Evaluate_Should_Return_All_Matches_In_Preference_Order_When_Several_Allergens_Match()
        {
            var result = _evaluator.Evaluate(
                List("en:milk", "en:eggs", "en:gluten", "en:milk"),
                None,
                List("en:gluten", "en:soybeans", "en:milk"),
                null);

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedAllergens.ShouldBe(new[] { "en:milk", "en:gluten" });
        }

        // ---------------------------------------------------------------------
        // Match por ingrediente (palabra o frase completa)
        // ---------------------------------------------------------------------

        [Theory]
        [InlineData("leche", "Harina de trigo, LECHE entera, sal")]
        [InlineData("Maní", "pasta de mani tostado")]
        [InlineData("mani", "Pasta de MANÍ")]
        [InlineData("aceite de palma", "harina, aceite de palma, azúcar")]
        [InlineData("aceite de palma", "harina, Aceite  de   Palma")]
        [InlineData("leche", "harina, _leche_ en polvo")]
        [InlineData("leche", "harina (leche, huevo)")]
        [InlineData("leche", "leche")]
        [InlineData("leche", "leche, harina")]
        [InlineData("leche", "harina, leche.")]
        [InlineData("crème fraîche", "Creme fraiche 30%")]
        [InlineData("aceite-de-palma", "aceite de palma")]
        public void Evaluate_Should_Return_Match_When_Term_Appears_As_Whole_Word(string term, string ingredients)
        {
            var result = _evaluator.Evaluate(None, List(term), null, ingredients);

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedIngredients.ShouldBe(new[] { term });
        }

        [Theory]
        [InlineData("leche", "lechuga, tomate")]
        [InlineData("sal", "salsa de soja")]
        [InlineData("gluten", "sin glutenina")]
        [InlineData("aceite de palma", "aceite de palmito")]
        [InlineData("palma", "palmas")]
        public void Evaluate_Should_Return_NoMatch_When_Term_Is_Only_Part_Of_A_Word(string term, string ingredients)
        {
            var result = _evaluator.Evaluate(None, List(term), null, ingredients);

            result.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
            result.MatchedIngredients.ShouldBeEmpty();
        }

        [Fact]
        public void Evaluate_Should_Return_All_Matches_As_Written_When_Several_Terms_Match()
        {
            var result = _evaluator.Evaluate(
                None,
                List("Azúcar", "leche", "maní", "AZUCAR"),
                null,
                "harina, azucar, leche");

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedIngredients.ShouldBe(new[] { "Azúcar", "leche" });
        }

        [Fact]
        public void Evaluate_Should_Return_Allergens_And_Ingredients_When_Both_Match()
        {
            var result = _evaluator.Evaluate(
                List("en:gluten", "en:fish"),
                List("aceite de palma"),
                List("en:gluten"),
                "harina de trigo, aceite de palma");

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedAllergens.ShouldBe(new[] { "en:gluten" });
            result.MatchedIngredients.ShouldBe(new[] { "aceite de palma" });
        }

        [Fact]
        public void Evaluate_Should_Return_Match_When_A_Term_Matches_Even_If_Allergens_Are_Missing()
        {
            // Match tiene prioridad: si algo coincide se informa, aunque falte otro dato.
            var result = _evaluator.Evaluate(List("en:milk"), List("palma"), null, "aceite de palma");

            result.Status.ShouldBe(PreferenceCheckStatus.Match);
            result.MatchedIngredients.ShouldBe(new[] { "palma" });
        }

        [Fact]
        public void Evaluate_Should_Not_Match_Allergen_By_Ingredients_Text_When_Tags_Are_Missing()
        {
            // Los alérgenos se comparan solo con los tags: sin tags no se puede verificar.
            var result = _evaluator.Evaluate(List("en:milk"), None, null, "en:milk, leche");

            result.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
            result.MatchedAllergens.ShouldBeEmpty();
        }

        // ---------------------------------------------------------------------
        // NotVerifiable (regla de negocio 2)
        // ---------------------------------------------------------------------

        [Fact]
        public void Evaluate_Should_Return_NotVerifiable_When_Allergens_Are_Watched_And_Tags_Are_Null()
        {
            var result = _evaluator.Evaluate(List("en:milk"), None, null, "harina, sal");

            result.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
            result.MatchedAllergens.ShouldBeEmpty();
            result.MatchedIngredients.ShouldBeEmpty();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Evaluate_Should_Return_NotVerifiable_When_Terms_Are_Watched_And_Ingredients_Are_Missing(string? ingredients)
        {
            var result = _evaluator.Evaluate(None, List("leche"), List("en:milk"), ingredients);

            result.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public void Evaluate_Should_Return_NotVerifiable_When_Product_Has_No_Data()
        {
            var result = _evaluator.Evaluate(List("en:milk"), List("leche"), null, null);

            result.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public void Evaluate_Should_Return_NotVerifiable_When_Allergens_Are_Missing_Even_If_Ingredients_Have_No_Match()
        {
            var result = _evaluator.Evaluate(List("en:milk"), List("palma"), null, "harina, sal");

            result.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        // ---------------------------------------------------------------------
        // NoMatch ("sin coincidencias en los datos disponibles")
        // ---------------------------------------------------------------------

        [Fact]
        public void Evaluate_Should_Return_NoMatch_When_Tags_Are_Empty_And_Ingredients_Have_No_Match()
        {
            // Lista vacía (no null) = el producto informa que no detectó alérgenos.
            var result = _evaluator.Evaluate(List("en:milk"), List("palma"), None, "harina, sal");

            result.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
            result.MatchedAllergens.ShouldBeEmpty();
            result.MatchedIngredients.ShouldBeEmpty();
        }

        [Fact]
        public void Evaluate_Should_Return_NoMatch_When_Only_Allergens_Are_Watched_And_Ingredients_Are_Missing()
        {
            // Para verificar alérgenos alcanza con los tags.
            var result = _evaluator.Evaluate(List("en:milk"), None, List("en:gluten"), null);

            result.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
        }

        [Fact]
        public void Evaluate_Should_Return_NoMatch_When_Only_Terms_Are_Watched_And_Tags_Are_Missing()
        {
            // Para verificar términos alcanza con los ingredientes.
            var result = _evaluator.Evaluate(None, List("palma"), null, "harina, sal");

            result.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
        }

        [Fact]
        public void Evaluate_Should_Ignore_Blank_Product_Tags_When_Comparing()
        {
            var result = _evaluator.Evaluate(List("en:milk"), None, List("", "  "), null);

            result.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
        }
    }
}
