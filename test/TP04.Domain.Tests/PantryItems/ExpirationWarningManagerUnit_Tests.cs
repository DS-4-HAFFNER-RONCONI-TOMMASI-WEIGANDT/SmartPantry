using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Xunit;

namespace TP04.PantryItems
{
    /// <summary>
    /// RF-15: pruebas unitarias de ExpirationWarningManager, con "hoy" fijo. Los
    /// repositorios son mocks de NSubstitute que responden con listas en memoria: no se
    /// usa base de datos ni se levanta ABP. El guardado real y el índice único están en
    /// ExpirationWarningManager_Tests.
    /// </summary>
    public class ExpirationWarningManagerUnit_Tests
    {
        private static readonly DateOnly Today = new(2026, 11, 10);

        private readonly Guid _ownerId = Guid.NewGuid();

        // Lo que "hay guardado" en cada prueba.
        private readonly List<PantryItem> _items = new();
        private readonly List<PantryWarning> _warnings = new();

        private readonly IRepository<PantryWarning, Guid> _warningRepository;
        private readonly ExpirationWarningOptions _options = new() { ThresholdDays = 3 };
        private readonly ExpirationWarningManager _manager;

        public ExpirationWarningManagerUnit_Tests()
        {
            var itemRepository = Substitute.For<IRepository<PantryItem, Guid>>();
            itemRepository.GetQueryableAsync().Returns(_ => _items.AsQueryable());

            _warningRepository = Substitute.For<IRepository<PantryWarning, Guid>>();
            _warningRepository.GetQueryableAsync().Returns(_ => _warnings.AsQueryable());
            _warningRepository
                .InsertAsync(Arg.Any<PantryWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    _warnings.Add(call.Arg<PantryWarning>());
                    return call.Arg<PantryWarning>();
                });

            var asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
            asyncExecuter
                .ToListAsync(Arg.Any<IQueryable<PantryItem>>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<IQueryable<PantryItem>>().ToList());
            asyncExecuter
                .ToListAsync(Arg.Any<IQueryable<PantryWarning>>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<IQueryable<PantryWarning>>().ToList());

            // DomainService pide a LazyServiceProvider el generador de Ids y el ejecutor
            // de consultas; en la aplicación lo completa ABP.
            var serviceProvider = Substitute.For<IAbpLazyServiceProvider>();
            serviceProvider.LazyGetService<IGuidGenerator>(Arg.Any<IGuidGenerator>())
                .Returns(SimpleGuidGenerator.Instance);
            serviceProvider.LazyGetRequiredService<IAsyncQueryableExecuter>().Returns(asyncExecuter);

            _manager = new ExpirationWarningManager(itemRepository, _warningRepository, Options.Create(_options))
            {
                LazyServiceProvider = serviceProvider
            };
        }

        // ---------- A quién se le advierte ----------

        [Theory]
        [InlineData(3, false)]  // día límite del umbral: incluido
        [InlineData(0, false)]  // vence hoy: todavía no está vencido
        [InlineData(-1, true)]  // venció ayer
        public async Task ProcessAsync_Should_Create_Warning_When_Item_Is_Within_Threshold_Or_Expired(
            int daysFromToday, bool isExpired)
        {
            var item = AddItem(Today.AddDays(daysFromToday));

            var result = await _manager.ProcessAsync(Today);

            result.Created.ShouldBe(1);
            var warning = _warnings.ShouldHaveSingleItem();
            warning.Id.ShouldNotBe(Guid.Empty);
            warning.PantryItemId.ShouldBe(item.Id);
            warning.ExpirationDate.ShouldBe(Today.AddDays(daysFromToday));
            warning.IsExpired.ShouldBe(isExpired);
            warning.IsActive.ShouldBeTrue();
        }

        [Fact]
        public async Task ProcessAsync_Should_Not_Warn_When_Item_Is_One_Day_Past_The_Threshold()
        {
            AddItem(Today.AddDays(4));

            (await _manager.ProcessAsync(Today)).TotalChanges.ShouldBe(0);

            _warnings.ShouldBeEmpty();
        }

        [Fact]
        public async Task ProcessAsync_Should_Not_Warn_When_Item_Has_No_Date()
        {
            AddItem(expirationDate: null);

            (await _manager.ProcessAsync(Today)).TotalChanges.ShouldBe(0);

            _warnings.ShouldBeEmpty();
        }

        [Fact]
        public async Task ProcessAsync_Should_Not_Warn_When_Item_Is_Consumed()
        {
            AddItem(Today).MarkAsConsumed();

            (await _manager.ProcessAsync(Today)).TotalChanges.ShouldBe(0);

            _warnings.ShouldBeEmpty();
        }

        [Fact]
        public async Task ProcessAsync_Should_Give_Each_Owner_Their_Own_Warning()
        {
            var otherOwnerId = Guid.NewGuid();
            var ownItem = AddItem(Today);
            var otherItem = AddItem(Today, otherOwnerId);

            (await _manager.ProcessAsync(Today)).Created.ShouldBe(2);

            _warnings.Single(w => w.PantryItemId == ownItem.Id).OwnerId.ShouldBe(_ownerId);
            _warnings.Single(w => w.PantryItemId == otherItem.Id).OwnerId.ShouldBe(otherOwnerId);
        }

        // ---------- Ejecución repetida y cambios ----------

        [Fact]
        public async Task ProcessAsync_Should_Change_Nothing_When_It_Runs_Twice()
        {
            AddItem(Today);
            await _manager.ProcessAsync(Today);

            var second = await _manager.ProcessAsync(Today);

            second.TotalChanges.ShouldBe(0);
            second.Unchanged.ShouldBe(1);
            _warnings.ShouldHaveSingleItem();
            await _warningRepository.DidNotReceive().UpdateAsync(
                Arg.Any<PantryWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ProcessAsync_Should_Update_The_Same_Warning_When_The_Date_Changes()
        {
            var item = AddItem(Today);
            await _manager.ProcessAsync(Today);
            item.ChangeExpirationDate(Today.AddDays(2));

            var result = await _manager.ProcessAsync(Today);

            result.Updated.ShouldBe(1);
            var warning = _warnings.ShouldHaveSingleItem();
            warning.ExpirationDate.ShouldBe(Today.AddDays(2));
            await _warningRepository.Received(1).UpdateAsync(
                warning, Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task ProcessAsync_Should_Deactivate_And_Reactivate_The_Same_Warning()
        {
            var item = AddItem(Today);
            await _manager.ProcessAsync(Today);
            var warning = _warnings.ShouldHaveSingleItem();

            // Sale del umbral: se desactiva, no se borra.
            item.ChangeExpirationDate(Today.AddDays(30));
            (await _manager.ProcessAsync(Today)).Deactivated.ShouldBe(1);
            warning.IsActive.ShouldBeFalse();

            // Sigue afuera: ya estaba inactiva y no cambia nada.
            (await _manager.ProcessAsync(Today)).Unchanged.ShouldBe(1);

            // Vuelve a entrar: se reactiva la misma.
            item.ChangeExpirationDate(Today);
            (await _manager.ProcessAsync(Today)).Reactivated.ShouldBe(1);
            warning.IsActive.ShouldBeTrue();
            _warnings.ShouldHaveSingleItem();
        }

        [Fact]
        public async Task ProcessAsync_Should_Deactivate_The_Warning_When_Item_Is_Consumed()
        {
            var item = AddItem(Today);
            await _manager.ProcessAsync(Today);
            item.MarkAsConsumed();

            (await _manager.ProcessAsync(Today)).Deactivated.ShouldBe(1);

            _warnings.ShouldHaveSingleItem().IsActive.ShouldBeFalse();
        }

        // ---------- Configuración ----------

        [Fact]
        public async Task ProcessAsync_Should_Throw_When_Threshold_Is_Negative()
        {
            _options.ThresholdDays = -1;

            await Should.ThrowAsync<InvalidOperationException>(() => _manager.ProcessAsync(Today));
        }

        // ---------- Ayudantes ----------

        private PantryItem AddItem(DateOnly? expirationDate, Guid? ownerId = null)
        {
            var item = new PantryItem(Guid.NewGuid(), ownerId ?? _ownerId, Guid.NewGuid(), expirationDate);
            _items.Add(item);
            return item;
        }
    }
}
