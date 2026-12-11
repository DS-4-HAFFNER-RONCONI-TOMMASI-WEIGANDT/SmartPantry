using TP04.ExternalProducts;
using TP04.Preferences;

namespace TP04.Products
{
    /// <summary>
    /// RF-08: resultado de guardar un producto de Open Food Facts.
    ///
    ///   - Found: el producto se guardó (o se actualizó) y viene en <see cref="Product"/>,
    ///     con su advertencia por preferencias en <see cref="PreferenceWarning"/>.
    ///   - NotFound, RateLimited o Unavailable: no se guardó nada y <see cref="Product"/>
    ///     y <see cref="PreferenceWarning"/> quedan en null. Es un resultado controlado,
    ///     no un error 500.
    /// </summary>
    public class SaveExternalProductResultDto
    {
        public ExternalProductLookupStatus Status { get; set; }

        public ProductDto? Product { get; set; }

        /// <summary>true si el código ya estaba guardado (se actualizaron sus datos externos).</summary>
        public bool AlreadyExisted { get; set; }

        /// <summary>
        /// TP final (RF-12 / HU-04): advertencia por las preferencias del usuario actual,
        /// calculada con los datos que quedaron guardados. null si no se guardó.
        /// </summary>
        public PreferenceWarningDto? PreferenceWarning { get; set; }
    }
}
