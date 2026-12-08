using TP04.EntityFrameworkCore;

namespace TP04.PantryItems
{
    /// <summary>
    /// HU-04: ejecuta las pruebas de las advertencias de la despensa contra la base SQLite
    /// en memoria de la suite ABP (aislada y nueva para cada prueba).
    /// </summary>
    public class EfCorePantryWarningAppService_Tests : PantryWarningAppService_Tests<TP04EntityFrameworkCoreTestModule>
    {
    }
}
