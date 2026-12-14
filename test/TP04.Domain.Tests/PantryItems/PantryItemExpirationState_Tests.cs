using System;
using Shouldly;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// RF-13: estado de vencimiento de un ítem (NoDate / Ok / ExpiringSoon / Expired).
    /// Pruebas unitarias puras con "hoy" fijo; el umbral por defecto es de 3 días y el
    /// día límite está incluido, igual que en el worker (RF-15).
    /// </summary>
    public class PantryItemExpirationState_Tests
    {
        private static readonly DateOnly Today = new DateOnly(2026, 11, 10);
        private static readonly Guid OwnerId = Guid.NewGuid();
        private static readonly Guid ProductId = Guid.NewGuid();
        private const int Threshold = ExpirationWarningConsts.DefaultThresholdDays;

        [Fact]
        public void GetExpirationState_Should_Be_NoDate_When_Item_Has_No_Expiration_Date()
        {
            var item = NewItem(null);

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.NoDate);
        }

        [Fact]
        public void GetExpirationState_Should_Be_Ok_When_Expiration_Is_After_Threshold()
        {
            var item = NewItem(Today.AddDays(Threshold + 1));

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.Ok);
        }

        [Fact]
        public void GetExpirationState_Should_Be_ExpiringSoon_When_Expiration_Is_On_Threshold_Limit_Day()
        {
            var item = NewItem(Today.AddDays(Threshold));

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.ExpiringSoon);
        }

        [Fact]
        public void GetExpirationState_Should_Be_ExpiringSoon_When_Expiration_Is_Within_Threshold()
        {
            var item = NewItem(Today.AddDays(1));

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.ExpiringSoon);
        }

        [Fact]
        public void GetExpirationState_Should_Be_ExpiringSoon_When_Item_Expires_Today()
        {
            var item = NewItem(Today);

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.ExpiringSoon);
        }

        [Fact]
        public void GetExpirationState_Should_Be_Expired_When_Expiration_Was_Yesterday()
        {
            var item = NewItem(Today.AddDays(-1));

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.Expired);
        }

        [Fact]
        public void GetExpirationState_Should_Be_Expired_When_Expiration_Was_Long_Ago()
        {
            var item = NewItem(Today.AddDays(-400));

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.Expired);
        }

        [Fact]
        public void GetExpirationState_Should_Be_Ok_When_Item_Is_Consumed_Even_If_Date_Passed()
        {
            // Regla 6: lo consumido es historial, no se advierte.
            var item = NewItem(Today.AddDays(-5), consumed: true);

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.Ok);
        }

        [Fact]
        public void GetExpirationState_Should_Be_NoDate_When_Item_Is_Consumed_Without_Date()
        {
            var item = NewItem(null, consumed: true);

            item.GetExpirationState(Today, Threshold).ShouldBe(PantryItemExpirationState.NoDate);
        }

        [Fact]
        public void GetExpirationState_Should_Use_The_Given_Threshold()
        {
            // Umbral 0: solo hoy cuenta como "por vencer".
            NewItem(Today).GetExpirationState(Today, 0).ShouldBe(PantryItemExpirationState.ExpiringSoon);
            NewItem(Today.AddDays(1)).GetExpirationState(Today, 0).ShouldBe(PantryItemExpirationState.Ok);

            // Umbral 7: el día límite entra y el siguiente no.
            NewItem(Today.AddDays(7)).GetExpirationState(Today, 7).ShouldBe(PantryItemExpirationState.ExpiringSoon);
            NewItem(Today.AddDays(8)).GetExpirationState(Today, 7).ShouldBe(PantryItemExpirationState.Ok);
        }

        [Fact]
        public void GetExpirationState_Should_Throw_When_Threshold_Is_Negative()
        {
            var item = NewItem(Today);

            Should.Throw<ArgumentOutOfRangeException>(() => item.GetExpirationState(Today, -1));
        }

        private static PantryItem NewItem(DateOnly? expirationDate, bool consumed = false)
        {
            var item = new PantryItem(Guid.NewGuid(), OwnerId, ProductId, expirationDate);
            if (consumed)
            {
                item.MarkAsConsumed();
            }

            return item;
        }
    }
}
