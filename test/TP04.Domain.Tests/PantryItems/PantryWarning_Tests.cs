using System;
using Shouldly;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// RF-15: reglas de la advertencia de vencimiento. Refresh y Deactivate devuelven
    /// si hubo cambios: de eso depende que repetir el proceso no modifique la base.
    /// Pruebas unitarias puras (los miembros internal son visibles para este proyecto).
    /// </summary>
    public class PantryWarning_Tests
    {
        private static readonly Guid ItemId = Guid.NewGuid();
        private static readonly Guid OwnerId = Guid.NewGuid();
        private static readonly DateOnly Expiration = new(2026, 11, 10);

        [Fact]
        public void Constructor_Should_Create_An_Active_Warning_With_The_Item_Data()
        {
            var id = Guid.NewGuid();

            var warning = new PantryWarning(
                id, ItemId, OwnerId, PantryWarningType.Expiration, Expiration, isExpired: true);

            warning.Id.ShouldBe(id);
            warning.PantryItemId.ShouldBe(ItemId);
            warning.OwnerId.ShouldBe(OwnerId);
            warning.Type.ShouldBe(PantryWarningType.Expiration);
            warning.ExpirationDate.ShouldBe(Expiration);
            warning.IsExpired.ShouldBeTrue();
            warning.IsActive.ShouldBeTrue();
        }

        [Fact]
        public void Refresh_Should_Return_False_When_Nothing_Changed()
        {
            var warning = CreateWarning();

            warning.Refresh(Expiration, isExpired: false).ShouldBeFalse();
        }

        [Fact]
        public void Refresh_Should_Update_The_Date_When_It_Changed()
        {
            var warning = CreateWarning();
            var newDate = Expiration.AddDays(1);

            warning.Refresh(newDate, isExpired: false).ShouldBeTrue();

            warning.ExpirationDate.ShouldBe(newDate);
        }

        [Fact]
        public void Refresh_Should_Mark_As_Expired_When_The_Date_Passed()
        {
            var warning = CreateWarning();

            warning.Refresh(Expiration, isExpired: true).ShouldBeTrue();

            warning.IsExpired.ShouldBeTrue();
        }

        [Fact]
        public void Refresh_Should_Reactivate_When_Inactive()
        {
            var warning = CreateWarning();
            warning.Deactivate();

            warning.Refresh(Expiration, isExpired: false).ShouldBeTrue();

            warning.IsActive.ShouldBeTrue();
        }

        [Fact]
        public void Deactivate_Should_Return_False_When_Already_Inactive()
        {
            var warning = CreateWarning();

            warning.Deactivate().ShouldBeTrue();
            warning.IsActive.ShouldBeFalse();

            warning.Deactivate().ShouldBeFalse();
        }

        private static PantryWarning CreateWarning()
        {
            return new PantryWarning(
                Guid.NewGuid(), ItemId, OwnerId, PantryWarningType.Expiration, Expiration, isExpired: false);
        }
    }
}
