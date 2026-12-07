namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3, RF-06): un resultado de la búsqueda por texto.
    /// Solo lo necesario para la lista; el detalle completo se pide por código (RF-07).
    /// Todo es opcional salvo el código (RF-09: null = el proveedor no lo informó).
    /// </summary>
    public class ExternalProductSummaryDto
    {
        public string Barcode { get; set; } = string.Empty;

        public string? Name { get; set; }

        public string? Brand { get; set; }

        public string? ImageUrl { get; set; }

        /// <summary>Nutri-Score de "a" a "e".</summary>
        public string? NutriScore { get; set; }
    }
}
