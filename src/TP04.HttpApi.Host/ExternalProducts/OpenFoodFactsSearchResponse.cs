using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3): respuesta exitosa del POST /search de Search-a-licious
    /// (SuccessSearchResponse en su documentación). Solo se leen los campos que usamos.
    ///
    /// Cada elemento de "hits" se lee como JsonElement porque su forma depende del
    /// índice de Open Food Facts (por ejemplo, "brands" puede venir como texto o como
    /// lista). OpenFoodFactsSearchClient lo interpreta campo por campo.
    /// Clase interna del cliente: nunca se expone como DTO del endpoint propio.
    /// </summary>
    internal sealed class OpenFoodFactsSearchResponse
    {
        [JsonPropertyName("hits")]
        public List<JsonElement>? Hits { get; set; }

        /// <summary>Total de productos que coinciden con la búsqueda.</summary>
        [JsonPropertyName("count")]
        public long? Count { get; set; }

        [JsonPropertyName("page")]
        public int? Page { get; set; }

        [JsonPropertyName("page_size")]
        public int? PageSize { get; set; }
    }
}
