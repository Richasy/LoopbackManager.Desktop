// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.Loopback;
using LoopbackManager.Shell.State;
using LoopbackManager.Shell.Views;
using Sprout.Semantics;

namespace LoopbackManager.Shell.Tests;

/// <summary>
/// Verifies <see cref="StatusBanners"/> owns save-error dismissal locally and re-opens the banner when a later save
/// fails again, even if the failure throws the same exception instance.
/// </summary>
[TestClass]
public sealed class StatusBannersTests
{
    // Dismissing the save-error InfoBar must hide it for that failed attempt while keeping pending edits intact, and
    // a subsequent failed save must re-open the banner.
    [TestMethod]
    public async Task SaveErrorBanner_DismissesCurrentFailure_AndReopensOnSubsequentFailureAsync()
    {
        var sharedFailure = new InvalidOperationException("write failed");
        var service = new FailingSaveService(sharedFailure);
        using var store = new AppStore(service);
        using var banners = new StatusBanners(store);
        banners.Mount();

        await store.ReloadAsync();
        store.Apps.Value!.Items[0].Set(true);

        Assert.IsFalse(await store.SaveAsync());
        var closeButton = FindInvokable(banners.Semantics!);
        Assert.IsNotNull(closeButton, "the save-failure banner must expose a close button when open.");

        closeButton.Invoked!();
        Assert.IsNull(FindInvokable(banners.Semantics!), "dismissing the banner must close it.");

        Assert.IsFalse(await store.SaveAsync());
        Assert.IsNotNull(FindInvokable(banners.Semantics!), "a subsequent failed save must reopen the banner.");
    }

    private static SemanticsNode? FindInvokable(SemanticsNode root)
        => root.Invoked is not null
            ? root
            : root.Children.Select(FindInvokable).FirstOrDefault(node => node is not null);

    private sealed class FailingSaveService(Exception saveException) : ILoopbackService
    {
        public Task<AppEnumerationResult> GetAppsAsync(CancellationToken cancellationToken)
            => Task.FromResult(new AppEnumerationResult(
            [
                new("test", "Test app", @"C:\Test", "S-1-15-2-1", "Test_1.0.0.0_x64__test", false),
            ]));

        public Task SetExemptionsAsync(IReadOnlyList<string> exemptSids, CancellationToken cancellationToken)
            => Task.FromException(saveException);
    }
}
