using TP04.EntityFrameworkCore;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-03): ejecuta las pruebas de preferencias contra la base SQLite en
    /// memoria de la suite ABP (aislada y nueva para cada prueba).
    /// </summary>
    public class EfCoreUserPreferenceAppService_Tests : UserPreferenceAppService_Tests<TP04EntityFrameworkCoreTestModule>
    {
    }
}
