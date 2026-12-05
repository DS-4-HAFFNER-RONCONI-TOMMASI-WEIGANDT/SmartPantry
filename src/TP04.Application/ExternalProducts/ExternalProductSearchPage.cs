using System.Collections.Generic;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-3): una página de resultados de la búsqueda por texto, ya traducida
/// del JSON del proveedor. Tipo interno de Application (no es un DTO de la API).
/// </summary>
public class ExternalProductSearchPage
{
    /// <summary>Total de productos que coinciden (todas las páginas).</summary>
    public long TotalCount { get; set; }

    public List<ExternalProductSummary> Items { get; set; } = new();
}
