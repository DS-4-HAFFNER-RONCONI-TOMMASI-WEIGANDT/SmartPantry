using TP04.ExternalProducts;

namespace TP04.Products
{
    /// <summary>
    /// RF-08: resultado de guardar un producto de Open Food Facts.
    ///
    ///   - Found: el producto se guardó (o se actualizó) y viene en <see cref="Product"/>.
    ///   - NotFound, RateLimited o Unavailable: no se guardó nada y <see cref="Product"/>
    ///     queda en null. Es un resultado controlado, no un error 500.
    ///
    /// Nombre acordado entre frentes: el Frente 3 le agrega la advertencia de preferencias.
    /// </summary>
    public class SaveExternalProductResultDto
    {
        public ExternalProductLookupStatus Status { get; set; }

        public ProductDto? Product { get; set; }

        /// <summary>true si el código ya estaba guardado (se actualizaron sus datos externos).</summary>
        public bool AlreadyExisted { get; set; }
    }
}
