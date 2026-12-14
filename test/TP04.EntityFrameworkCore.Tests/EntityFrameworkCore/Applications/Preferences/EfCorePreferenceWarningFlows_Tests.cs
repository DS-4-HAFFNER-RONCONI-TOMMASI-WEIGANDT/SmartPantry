using TP04.EntityFrameworkCore;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12 / HU-04): ejecuta la integración de advertencias por preferencias
    /// contra la base SQLite en memoria de la suite ABP (aislada y nueva para cada prueba).
    /// </summary>
    public class EfCorePreferenceWarningFlows_Tests : PreferenceWarningFlows_Tests<TP04EntityFrameworkCoreTestModule>
    {
    }
}
