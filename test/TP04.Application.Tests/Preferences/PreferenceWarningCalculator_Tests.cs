using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;
using Xunit;

namespace TP04.Preferences
{
    /// <summary>
    /// TP final (RF-12 / HU-04): pruebas unitarias de PreferenceWarningCalculator.
    ///
    /// El repositorio y el usuario actual son mocks de NSubstitute (sin base de datos).
    /// El evaluador es el real: así se prueba que el calculador le pasa bien las
    /// preferencias y mapea su resultado al DTO.
    /// </summary>
    public class PreferenceWarningCalculator_Tests
    {
        private static readonly Guid CurrentUserId = Guid.NewGuid();

        private readonly IRepository<UserPreference, Guid> _repository;
        private readonly ICurrentUser _currentUser;
        private readonly PreferenceWarningCalculator _calculator;

        public PreferenceWarningCalculator_Tests()
        {
            _repository = Substitute.For<IRepository<UserPreference, Guid>>();
            _currentUser = Substitute.For<ICurrentUser>();
            _currentUser.Id.Returns(CurrentUserId);

            _calculator = new PreferenceWarningCalculator(_repository, _currentUser, new PreferenceWarningEvaluator());
        }

        // ---------------------------------------------------------------------
        // FindForCurrentUserAsync
        // ---------------------------------------------------------------------

        [Fact]
        public async Task FindForCurrentUserAsync_Should_Return_Preference_Of_Current_User_When_It_Exists()
        {
            var mine = Preference(CurrentUserId, new[] { "en:milk" }, Array.Empty<string>(), showAlerts: true);
            RepositoryReturns(mine);

            var result = await _calculator.FindForCurrentUserAsync();

            result.ShouldBe(mine);
        }

        [Fact]
        public async Task FindForCurrentUserAsync_Should_Filter_By_Current_User_When_Querying()
        {
            Expression<Func<UserPreference, bool>>? usedFilter = null;
            _repository
                .FindAsync(Arg.Do<Expression<Func<UserPreference, bool>>>(f => usedFilter = f), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<UserPreference?>(null));

            await _calculator.FindForCurrentUserAsync();

            // Regla de negocio 3: el filtro acepta la fila del usuario actual y no la de otro.
            usedFilter.ShouldNotBeNull();
            var filter = usedFilter.Compile();
            filter(Preference(CurrentUserId, null, null, true)).ShouldBeTrue();
            filter(Preference(Guid.NewGuid(), null, null, true)).ShouldBeFalse();
        }

        [Fact]
        public async Task FindForCurrentUserAsync_Should_Return_Null_When_User_Has_No_Preferences()
        {
            RepositoryReturns(null);

            var result = await _calculator.FindForCurrentUserAsync();

            result.ShouldBeNull();
        }

        [Fact]
        public async Task FindForCurrentUserAsync_Should_Return_Null_Without_Querying_When_There_Is_No_User()
        {
            _currentUser.Id.Returns((Guid?)null);

            var result = await _calculator.FindForCurrentUserAsync();

            result.ShouldBeNull();
            _repository.ReceivedCalls().ShouldBeEmpty();
        }

        // ---------------------------------------------------------------------
        // Calculate
        // ---------------------------------------------------------------------

        [Fact]
        public void Calculate_Should_Return_NoPreferences_With_ShowAlerts_When_Preference_Is_Null()
        {
            var warning = _calculator.Calculate(null, new List<string> { "en:milk" }, "leche");

            warning.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            warning.ShowAlerts.ShouldBeTrue();
            warning.MatchedAllergens.ShouldBeEmpty();
            warning.MatchedIngredients.ShouldBeEmpty();
        }

        [Fact]
        public void Calculate_Should_Return_Match_With_Found_Values_When_Product_Matches()
        {
            var preference = Preference(CurrentUserId, new[] { "en:milk", "en:gluten" }, new[] { "aceite de palma" }, true);

            var warning = _calculator.Calculate(
                preference,
                new List<string> { "en:milk", "en:nuts" },
                "Azúcar, aceite de palma, avellanas");

            warning.Status.ShouldBe(PreferenceCheckStatus.Match);
            warning.MatchedAllergens.ShouldBe(new[] { "en:milk" });
            warning.MatchedIngredients.ShouldBe(new[] { "aceite de palma" });
            warning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public void Calculate_Should_Return_NotVerifiable_When_Product_Has_No_Allergens_Nor_Ingredients()
        {
            var preference = Preference(CurrentUserId, new[] { "en:milk" }, new[] { "maní" }, true);

            var warning = _calculator.Calculate(preference, null, null);

            // Regla de negocio 2: sin datos no se puede decir "sin coincidencias".
            warning.Status.ShouldBe(PreferenceCheckStatus.NotVerifiable);
        }

        [Fact]
        public void Calculate_Should_Return_NoMatch_When_Data_Is_Available_And_Nothing_Matches()
        {
            var preference = Preference(CurrentUserId, new[] { "en:milk" }, new[] { "maní" }, true);

            var warning = _calculator.Calculate(preference, new List<string>(), "Azúcar, cacao");

            warning.Status.ShouldBe(PreferenceCheckStatus.NoMatch);
        }

        [Fact]
        public void Calculate_Should_Copy_ShowAlerts_When_User_Turned_Alerts_Off()
        {
            var preference = Preference(CurrentUserId, new[] { "en:milk" }, null, showAlerts: false);

            var warning = _calculator.Calculate(preference, new List<string> { "en:milk" }, "leche");

            warning.Status.ShouldBe(PreferenceCheckStatus.Match);
            warning.ShowAlerts.ShouldBeFalse();
        }

        [Fact]
        public void Calculate_Should_Not_Query_Repository_When_Preference_Is_Given()
        {
            var preference = Preference(CurrentUserId, new[] { "en:milk" }, null, true);

            _calculator.Calculate(preference, new List<string> { "en:milk" }, null);
            _calculator.Calculate(preference, new List<string>(), "agua");

            // Lo usa el listado de la despensa: una sola carga de preferencias por pedido.
            _repository.ReceivedCalls().ShouldBeEmpty();
        }

        // ---------------------------------------------------------------------
        // CalculateForCurrentUserAsync
        // ---------------------------------------------------------------------

        [Fact]
        public async Task CalculateForCurrentUserAsync_Should_Use_Saved_Preferences_When_They_Exist()
        {
            RepositoryReturns(Preference(CurrentUserId, new[] { "en:milk" }, null, true));

            var warning = await _calculator.CalculateForCurrentUserAsync(new List<string> { "en:milk" }, null);

            warning.Status.ShouldBe(PreferenceCheckStatus.Match);
            warning.MatchedAllergens.ShouldBe(new[] { "en:milk" });
        }

        [Fact]
        public async Task CalculateForCurrentUserAsync_Should_Return_NoPreferences_When_User_Has_None()
        {
            RepositoryReturns(null);

            var warning = await _calculator.CalculateForCurrentUserAsync(new List<string> { "en:milk" }, "leche");

            warning.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
            warning.ShowAlerts.ShouldBeTrue();
        }

        [Fact]
        public async Task CalculateForCurrentUserAsync_Should_Return_NoPreferences_When_There_Is_No_User()
        {
            _currentUser.Id.Returns((Guid?)null);

            var warning = await _calculator.CalculateForCurrentUserAsync(new List<string> { "en:milk" }, "leche");

            warning.Status.ShouldBe(PreferenceCheckStatus.NoPreferences);
        }

        // ---------------------------------------------------------------------

        private void RepositoryReturns(UserPreference? preference)
        {
            _repository
                .FindAsync(Arg.Any<Expression<Func<UserPreference, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(preference));
        }

        private static UserPreference Preference(
            Guid ownerId,
            IEnumerable<string>? allergens,
            IEnumerable<string>? ingredients,
            bool showAlerts)
        {
            var preference = new UserPreference(Guid.NewGuid(), ownerId);
            preference.Update(allergens, ingredients, showAlerts);
            return preference;
        }
    }
}
