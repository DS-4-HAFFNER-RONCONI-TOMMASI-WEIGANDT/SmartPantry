using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// Respuesta de Product Opener API v3 (GET /api/v3/product/{barcode}).
    /// Solo se deserializan los campos que usa SmartPantry; el resto se ignora.
    /// Clase interna del cliente: nunca se expone como DTO del endpoint propio.
    /// </summary>
    internal sealed class OpenFoodFactsProductResponse
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        /// <summary>"success", "success_with_warnings" o "failure".</summary>
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("product")]
        public OpenFoodFactsProduct? Product { get; set; }
    }

    /// <summary>
    /// Campos del producto solicitados con el parámetro "fields".
    /// Cualquiera puede faltar en la respuesta del proveedor.
    /// </summary>
    internal sealed class OpenFoodFactsProduct
    {
        [JsonPropertyName("product_name")]
        public string? ProductName { get; set; }

        [JsonPropertyName("product_name_es")]
        public string? ProductNameEs { get; set; }

        [JsonPropertyName("brands")]
        public string? Brands { get; set; }

        [JsonPropertyName("image_front_url")]
        public string? ImageFrontUrl { get; set; }

        [JsonPropertyName("image_url")]
        public string? ImageUrl { get; set; }

        // TP final (F1-1, RF-07): datos ampliados del detalle.

        /// <summary>
        /// Categorías. Normalmente es un texto separado por comas ("Snacks, Dulces"),
        /// pero se lee como JsonElement para tolerar también una lista sin romper la consulta.
        /// </summary>
        [JsonPropertyName("categories")]
        public JsonElement? Categories { get; set; }

        [JsonPropertyName("ingredients_text")]
        public string? IngredientsText { get; set; }

        [JsonPropertyName("ingredients_text_es")]
        public string? IngredientsTextEs { get; set; }

        /// <summary>Tags canónicos de alérgenos, por ejemplo "en:milk".</summary>
        [JsonPropertyName("allergens_tags")]
        public List<string>? AllergensTags { get; set; }

        /// <summary>"a" a "e", o valores como "unknown" / "not-applicable".</summary>
        [JsonPropertyName("nutriscore_grade")]
        public string? NutriscoreGrade { get; set; }

        /// <summary>
        /// Grupo NOVA. Suele ser un número (1 a 4), pero algunos productos viejos lo
        /// traen como texto o vacío: se lee como JsonElement y se interpreta a mano,
        /// así un valor raro queda en null en lugar de hacer fallar toda la consulta.
        /// </summary>
        [JsonPropertyName("nova_group")]
        public JsonElement? NovaGroup { get; set; }
    }
}
