using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3): cuerpo JSON del POST /search de Search-a-licious.
    /// Nombres según la documentación oficial (q, page, page_size, fields, langs).
    /// Clase interna del cliente: nunca se expone como DTO del endpoint propio.
    /// </summary>
    internal sealed class OpenFoodFactsSearchRequest
    {
        /// <summary>Texto a buscar.</summary>
        [JsonPropertyName("q")]
        public string Q { get; set; } = string.Empty;

        /// <summary>Número de página, empezando en 1.</summary>
        [JsonPropertyName("page")]
        public int Page { get; set; } = 1;

        [JsonPropertyName("page_size")]
        public int PageSize { get; set; } = 10;

        /// <summary>Campos que se piden: solo los que usa la lista de resultados.</summary>
        [JsonPropertyName("fields")]
        public List<string> Fields { get; set; } = new();

        /// <summary>Idiomas en los que se busca el texto.</summary>
        [JsonPropertyName("langs")]
        public List<string> Langs { get; set; } = new();
    }
}
