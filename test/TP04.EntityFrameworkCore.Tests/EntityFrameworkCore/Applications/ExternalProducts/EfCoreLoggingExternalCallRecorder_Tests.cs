using TP04.EntityFrameworkCore;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (HU-05): ejecuta las pruebas del registro de llamadas externas contra la
/// base SQLite en memoria de la suite ABP (aislada y nueva para cada prueba).
/// </summary>
public class EfCoreLoggingExternalCallRecorder_Tests : LoggingExternalCallRecorderIntegration_Tests<TP04EntityFrameworkCoreTestModule>
{
}
