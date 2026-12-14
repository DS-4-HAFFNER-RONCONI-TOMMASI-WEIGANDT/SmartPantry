using System.ComponentModel.DataAnnotations;
using TP04.ExternalProducts;

namespace TP04.Products
{
    /// <summary>
    /// RF-08: entrada para guardar en el catálogo interno un producto de Open Food Facts.
    /// Solo viaja el código de barras: los datos del producto los trae el servidor desde
    /// el proveedor (el cliente no puede mandar nombre, alérgenos, etc.).
    /// Mismas reglas que la consulta por código (ExternalProductSearchDto).
    /// </summary>
    public class SaveExternalProductDto
    {
        [Required(ErrorMessage = "El código de barras es obligatorio.")]
        [RegularExpression(
            ExternalProductConsts.BarcodePattern,
            ErrorMessage = "El código de barras debe tener entre 8 y 14 dígitos numéricos.")]
        public string Barcode { get; set; } = string.Empty;
    }
}
