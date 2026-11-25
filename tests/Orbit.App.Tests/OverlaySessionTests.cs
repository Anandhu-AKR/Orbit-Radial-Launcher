using Microsoft.Extensions.DependencyInjection;
using Orbit.App.Views;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using System.Windows.Threading;
using Xunit;

namespace Orbit.App.Tests;

public class OverlaySessionTests
{
    [Fact]
    public Task FirstOpeningWinsAndShutdownDiscardsLateWindow() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var coordinator = new OverlayCoordinator(Dispatcher.CurrentDispatcher);
        var pending = new TaskCompletionSource<OverlayWindow?>();
        OverlaySession? captured = null;
        var first = coordinator.OpenAsync(session =>
        {
            captured = session;
            return pending.Task;
        });
        int competitors = 0;
        for (int i = 0; i < 10; i++)
            await coordinator.OpenAsync(_ => { competitors++; return Task.FromResult<OverlayWindow?>(null); });

        var shutdown = coordinator.Shutdown();
        Assert.True(captured!.Token.IsCancellationRequested);
        var stale = CreateRadial(new ServiceCollection().BuildServiceProvider());
        pending.SetResult(stale);
        await first;
        await shutdown;
        Assert.True(stale.IsDismissed);
        Assert.False(stale.IsVisible);
        Assert.Equal(0, competitors);
    });

    [Fact]
    public Task EscapeCancelsPendingOpen() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        bool escapeHeld = false;
        var coordinator = new OverlayCoordinator(Dispatcher.CurrentDispatcher, () => escapeHeld);
        var open = coordinator.OpenAsync(async session =>
        {
            escapeHeld = true;
            await Task.Delay(Timeout.Infinite, session.Token);
            return null;
        });

        await open.WaitAsync(TimeSpan.FromSeconds(3));
        bool nextOpened = false;
        await coordinator.OpenAsync(_ =>
        {
            nextOpened = true;
            return Task.FromResult<OverlayWindow?>(null);
        });
        Assert.True(nextOpened);
    });

    [Fact]
    public Task OneHundredFreshRadialSessionsEachCloseOnce() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var coordinator = new OverlayCoordinator(Dispatcher.CurrentDispatcher);
        var seen = new HashSet<Guid>();
        int closed = 0;

        for (int i = 0; i < 100; i++)
        {
            var radial = CreateRadial(services);
            radial.Closed += (_, _) => closed++;
            await coordinator.OpenAsync(session =>
            {
                Assert.True(seen.Add(session.Id));
                return Task.FromResult<OverlayWindow?>(radial);
            });

            Assert.True(radial.IsVisible);
            Assert.True(radial.Dismiss());
            Assert.True(radial.Session!.Token.IsCancellationRequested);
            Assert.False(radial.Dismiss());
        }

        Assert.Equal(100, closed);
    }, TimeSpan.FromSeconds(45));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ExpiredOrMismatchedContextNeverExecutes(bool expired) => RadialLifecycleTests.OnStaAsync(async () =>
    {
        using var services = new ServiceCollection().AddSingleton<INotificationService, NoNotifications>()
            .BuildServiceProvider();
        var coordinator = new OverlayCoordinator(Dispatcher.CurrentDispatcher);
        var radial = CreateRadial(services);
        var sector = new RadialSector();
        int actions = 0;

        await coordinator.OpenAsync(session =>
        {
            var snapshot = new ContextSnapshot
            {
                SessionId = expired ? session.Id : Guid.NewGuid(),
                ExpiresAt = expired ? DateTime.UtcNow.AddSeconds(-1) : DateTime.UtcNow.AddMinutes(1)
            };
            radial.LoadContextMenu(new RadialMenu { Sectors = [sector] }, snapshot,
                [new ContextActionDescriptor { CustomExecution = (_, _) =>
                {
                    actions++;
                    return Task.FromResult(ActionResult.Ok());
                } }]);
            return Task.FromResult<OverlayWindow?>(radial);
        });

        await radial.SelectSectorAsync(sector);
        Assert.True(radial.IsDismissed);
        Assert.Equal(0, actions);
    });

    private static RadialMenuWindow CreateRadial(IServiceProvider services) => new(services)
    {
        Left = -20000, Top = -20000, Opacity = 0, ShowActivated = false
    };

    internal sealed class NoNotifications : INotificationService
    {
        public void ShowSuccess(string message, string? title = null) { }
        public void ShowError(string message, string? title = null) { }
        public void ShowInfo(string message, string? title = null) { }
    }
}
