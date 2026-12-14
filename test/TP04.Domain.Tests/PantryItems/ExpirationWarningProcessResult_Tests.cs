using Shouldly;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// RF-15: resumen de una ejecución del proceso de vencimientos.
    /// </summary>
    public class ExpirationWarningProcessResult_Tests
    {
        // Valores distintos entre sí: si se confunden dos contadores, la prueba falla.
        private readonly ExpirationWarningProcessResult _result = new()
        {
            Created = 1,
            Updated = 2,
            Reactivated = 4,
            Deactivated = 8,
            Unchanged = 16
        };

        [Fact]
        public void TotalChanges_Should_Not_Count_Unchanged()
        {
            _result.TotalChanges.ShouldBe(15);
        }

        [Fact]
        public void ToString_Should_Show_Every_Counter()
        {
            _result.ToString().ShouldBe(
                "creadas=1, actualizadas=2, reactivadas=4, desactivadas=8, sin cambios=16");
        }
    }
}
