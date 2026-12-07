using System.Collections.Generic;

namespace TP04.ExternalProducts
{
    /// <summary>
    /// TP final (F1-3, RF-06): salida propia de la búsqueda por texto.
    ///
    /// Status reutiliza los estados de la consulta por código:
    ///   Found       → hay al menos un resultado en esta página;
    ///   NotFound    → no hay ningún resultado;
    ///   RateLimited → Open Food Facts limitó las búsquedas;
    ///   Unavailable → Open Food Facts no respondió o respondió algo inutilizable.
    /// Fuera de Found, TotalCount es 0 e Items está vacío. Nunca es un error 500.
    /// </summary>
    public class ExternalProductSearchResultDto
    {
        public ExternalProductLookupStatus Status { get; set; }

        public long TotalCount { get; set; }

        public List<ExternalProductSummaryDto> Items { get; set; } = new();
    }
}
