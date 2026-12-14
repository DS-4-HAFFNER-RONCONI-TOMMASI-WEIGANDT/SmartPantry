using Shouldly;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03 / RF-12): forma normalizada para comparar términos sin
    /// distinguir mayúsculas ni acentos. La "ñ" se conserva.
    /// </summary>
    public class PreferenceTextNormalizer_Tests
    {
        [Theory]
        [InlineData("  Maní  ", "mani")]
        [InlineData("AZÚCAR", "azucar")]
        [InlineData("àâä èêë ìîï òôö ùûü", "aaa eee iii ooo uuu")]
        [InlineData("áéíóú", "aeiou")]
        [InlineData("Ç ç", "c c")]
        [InlineData("Crème Fraîche", "creme fraiche")]
        [InlineData("aceite de palma", "aceite de palma")]
        public void Normalize_Should_Remove_Case_And_Accents_When_Text_Has_Them(string text, string expected)
        {
            PreferenceTextNormalizer.Normalize(text).ShouldBe(expected);
        }

        [Fact]
        public void Normalize_Should_Keep_Enye_When_Text_Has_It()
        {
            PreferenceTextNormalizer.Normalize("Ñandú").ShouldBe("ñandu");
        }
    }
}
