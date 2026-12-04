namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-1): resultado interno de una consulta por código al catálogo externo,
/// tal como lo devuelve <see cref="ExternalCatalogGateway"/>.
///
/// Status dice cómo terminó la consulta (encontrado, no encontrado, límite de
/// solicitudes o proveedor no disponible). Product solo tiene valor cuando el estado
/// es Found, y ya viene normalizado (sin espacios sobrantes ni valores inválidos).
/// No es un DTO de la API: lo usan los AppServices (Frente 1 y Frente 2).
/// </summary>
public class ExternalCatalogLookup
{
    public ExternalCatalogLookup(ExternalProductLookupStatus status, ExternalProductDto? product = null)
    {
        Status = status;
        Product = product;
    }

    public ExternalProductLookupStatus Status { get; }

    public ExternalProductDto? Product { get; }
}
