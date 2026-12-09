namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-3): datos mínimos de un producto encontrado por texto.
/// Todo es opcional salvo el código (null = el proveedor no lo informó).
/// </summary>
public class ExternalProductSummary
{
    public string Barcode { get; set; } = string.Empty;

    public string? Name { get; set; }

    public string? Brand { get; set; }

    public string? ImageUrl { get; set; }

    public string? NutriScore { get; set; }
}
