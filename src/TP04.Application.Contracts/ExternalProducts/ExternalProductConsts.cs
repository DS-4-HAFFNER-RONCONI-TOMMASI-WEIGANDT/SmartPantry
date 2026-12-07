namespace TP04.ExternalProducts
{
    /// <summary>
    /// Reglas del código de barras aceptado por la consulta externa (TP07 / RF-05).
    ///
    /// Se aceptan los formatos GTIN usuales: EAN-8 (8), UPC-A (12), EAN-13 (13) y
    /// GTIN-14 (14). Solo dígitos 0-9; se toleran espacios al inicio o al final porque
    /// el AppService los recorta antes de consultar. El dígito verificador no se
    /// valida: si el código no existe, el proveedor responde "no encontrado".
    ///
    /// TP final (F1-3, RF-06): límites de la búsqueda por texto. El texto se cuenta
    /// sin los espacios del principio y del final.
    /// </summary>
    public static class ExternalProductConsts
    {
        public const int MinBarcodeLength = 8;
        public const int MaxBarcodeLength = 14;

        public const string BarcodePattern = @"^\s*[0-9]{8,14}\s*$";

        public const int MinSearchTextLength = 2;
        public const int MaxSearchTextLength = 100;

        /// <summary>Resultados por página por defecto en la búsqueda por texto.</summary>
        public const int DefaultSearchPageSize = 10;

        /// <summary>
        /// Máximo de resultados por página: Open Food Facts limita las búsquedas, así que
        /// no se le piden páginas enormes.
        /// </summary>
        public const int MaxSearchPageSize = 50;
    }
}
