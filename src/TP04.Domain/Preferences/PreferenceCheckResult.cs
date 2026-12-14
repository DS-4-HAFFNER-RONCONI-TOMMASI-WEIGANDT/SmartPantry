using System.Collections.Generic;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12): resultado de <see cref="PreferenceWarningEvaluator"/>.
    /// No se guarda en la base: las advertencias se calculan cada vez que se consultan.
    /// </summary>
    public class PreferenceCheckResult
    {
        public PreferenceCheckStatus Status { get; }

        /// <summary>Tags vigilados que el producto informa ("en:milk"), en el orden de las preferencias.</summary>
        public IReadOnlyList<string> MatchedAllergens { get; }

        /// <summary>Términos vigilados que aparecen en los ingredientes, tal como los escribió el usuario.</summary>
        public IReadOnlyList<string> MatchedIngredients { get; }

        public PreferenceCheckResult(
            PreferenceCheckStatus status,
            IReadOnlyList<string> matchedAllergens,
            IReadOnlyList<string> matchedIngredients)
        {
            Status = status;
            MatchedAllergens = matchedAllergens;
            MatchedIngredients = matchedIngredients;
        }
    }
}
