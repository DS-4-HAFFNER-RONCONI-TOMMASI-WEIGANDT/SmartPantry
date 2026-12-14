using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Volo.Abp.Domain.Services;

namespace TP04.Preferences
{
    /// <summary>
    /// <<DomainService>>
    /// TP final (RF-12 / regla de negocio 2): compara las preferencias del usuario con
    /// los datos de un producto y decide el estado de la advertencia.
    ///
    /// Es un Domain Service porque la regla usa datos de dos lugares (las preferencias
    /// y el producto, guardado o del proveedor) y no pertenece a ninguno de los dos.
    /// No tiene dependencias: recibe listas simples, así sirve igual para los datos de
    /// Open Food Facts y para los del producto guardado.
    ///
    /// Regla, en este orden:
    ///  1. sin alérgenos ni ingredientes vigilados → NoPreferences;
    ///  2. algún alérgeno vigilado está en los tags del producto, o algún término
    ///     vigilado aparece como palabra o frase completa en los ingredientes → Match;
    ///  3. se vigilan alérgenos y el producto no los informa (null), o se vigilan
    ///     términos y el producto no tiene ingredientes → NotVerifiable;
    ///  4. en otro caso → NoMatch ("sin coincidencias en los datos disponibles").
    ///
    /// Alérgenos del producto: null = no informado; lista vacía = informado, sin
    /// alérgenos (así los entrega el catálogo externo y Product.GetAllergenTags()).
    /// Los alérgenos se comparan solo con los tags, no con el texto de ingredientes.
    /// </summary>
    public class PreferenceWarningEvaluator : DomainService
    {
        public PreferenceCheckResult Evaluate(
            IEnumerable<string>? watchedAllergens,
            IEnumerable<string>? watchedIngredients,
            IEnumerable<string>? productAllergenTags,
            string? productIngredientsText)
        {
            var allergens = CleanList(watchedAllergens, a => a.ToLowerInvariant());
            var ingredients = CleanList(watchedIngredients, ToSearchableText);

            if (allergens.Count == 0 && ingredients.Count == 0)
            {
                return EmptyResult(PreferenceCheckStatus.NoPreferences);
            }

            var matchedAllergens = productAllergenTags is null
                ? new List<string>()
                : MatchAllergens(allergens, productAllergenTags);

            var hasIngredients = !string.IsNullOrWhiteSpace(productIngredientsText);
            var matchedIngredients = hasIngredients
                ? MatchIngredients(ingredients, productIngredientsText!)
                : new List<string>();

            if (matchedAllergens.Count > 0 || matchedIngredients.Count > 0)
            {
                return new PreferenceCheckResult(PreferenceCheckStatus.Match, matchedAllergens, matchedIngredients);
            }

            // Regla de negocio 2: sin coincidencias no alcanza para decir NoMatch si
            // faltó el dato necesario para verificar lo que el usuario vigila.
            var missingAllergens = allergens.Count > 0 && productAllergenTags is null;
            var missingIngredients = ingredients.Count > 0 && !hasIngredients;

            var status = missingAllergens || missingIngredients
                ? PreferenceCheckStatus.NotVerifiable
                : PreferenceCheckStatus.NoMatch;

            return EmptyResult(status);
        }

        private static PreferenceCheckResult EmptyResult(PreferenceCheckStatus status)
        {
            return new PreferenceCheckResult(status, new List<string>(), new List<string>());
        }

        /// <summary>Tags vigilados que el producto informa, en el orden de las preferencias.</summary>
        private static List<string> MatchAllergens(List<CleanValue> watched, IEnumerable<string> productTags)
        {
            var tags = productTags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim().ToLowerInvariant())
                .ToHashSet();

            return watched.Where(a => tags.Contains(a.Key)).Select(a => a.Original).ToList();
        }

        /// <summary>
        /// Busca cada término como palabra o frase completa: el texto y el término se
        /// pasan a <see cref="ToSearchableText"/> y se rodean de espacios, así
        /// " leche " no aparece dentro de " lechuga ".
        /// </summary>
        private static List<string> MatchIngredients(List<CleanValue> watched, string ingredientsText)
        {
            var text = " " + ToSearchableText(ingredientsText) + " ";

            return watched.Where(i => text.Contains(" " + i.Key + " ")).Select(i => i.Original).ToList();
        }

        /// <summary>
        /// Sin mayúsculas ni acentos (PreferenceTextNormalizer), con todo lo que no es
        /// letra ni número convertido en espacio (comas, paréntesis, guiones y los
        /// "_leche_" con que Open Food Facts marca alérgenos) y con espacios simples.
        /// Ejemplo: "Harina, LECHE (entera)" → "harina leche entera".
        /// </summary>
        private static string ToSearchableText(string text)
        {
            var normalized = PreferenceTextNormalizer.Normalize(text);
            var result = new StringBuilder(normalized.Length);

            foreach (var c in normalized)
            {
                result.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }

            var words = result.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return string.Join(' ', words);
        }

        /// <summary>
        /// Ignora null, vacíos y repetidos. Guarda la forma original (para mostrarla)
        /// y la clave con la que se compara.
        /// </summary>
        private static List<CleanValue> CleanList(IEnumerable<string>? values, Func<string, string> toKey)
        {
            var result = new List<CleanValue>();
            var seen = new HashSet<string>();

            foreach (var value in values ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                var original = value.Trim();
                var key = toKey(original);

                // Un término hecho solo de signos ("---") no tiene nada que buscar.
                if (key.Length > 0 && seen.Add(key))
                {
                    result.Add(new CleanValue(original, key));
                }
            }

            return result;
        }

        /// <summary>Un valor vigilado: cómo lo escribió el usuario y la clave para comparar.</summary>
        private class CleanValue
        {
            public string Original { get; }
            public string Key { get; }

            public CleanValue(string original, string key)
            {
                Original = original;
                Key = key;
            }
        }
    }
}
