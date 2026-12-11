using System.Text;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03 / RF-12): forma normalizada de un texto para comparar términos
    /// sin distinguir mayúsculas ni acentos ("Maní" = "mani").
    ///
    /// Se reemplazan a mano las vocales con tilde, acento grave, circunflejo o diéresis
    /// y la "ç", porque Open Food Facts trae ingredientes en otros idiomas (francés,
    /// portugués, italiano...). La "ñ" se conserva: es otra letra ("año" no es "ano").
    ///
    /// Solo sirve para comparar: lo que se guarda y se muestra es el texto original.
    /// Lo usa UserPreference (duplicados) y lo reutiliza la regla de advertencias
    /// (RF-12, PreferenceWarningEvaluator).
    /// </summary>
    public static class PreferenceTextNormalizer
    {
        public static string Normalize(string text)
        {
            var lower = text.Trim().ToLowerInvariant();
            var result = new StringBuilder(lower.Length);

            foreach (var c in lower)
            {
                result.Append(RemoveAccent(c));
            }

            return result.ToString();
        }

        private static char RemoveAccent(char c)
        {
            return c switch
            {
                'á' or 'à' or 'â' or 'ä' => 'a',
                'é' or 'è' or 'ê' or 'ë' => 'e',
                'í' or 'ì' or 'î' or 'ï' => 'i',
                'ó' or 'ò' or 'ô' or 'ö' => 'o',
                'ú' or 'ù' or 'û' or 'ü' => 'u',
                'ç' => 'c',
                _ => c
            };
        }
    }
}
