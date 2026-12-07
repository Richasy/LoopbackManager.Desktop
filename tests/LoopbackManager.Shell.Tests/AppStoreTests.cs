// Copyright (c) Richasy. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;
using LoopbackManager.Shell.Loopback;
using LoopbackManager.Shell.State;

namespace LoopbackManager.Shell.Tests;

/// <summary>
/// Verifies <see cref="AppStore"/> reactive state, filtering, concurrency, and full-set save safety over an in-memory
/// <see cref="ILoopbackService"/> fake (no host FirewallAPI calls or OS loopback mutations).
/// </summary>
[TestClass]
public sealed class AppStoreTests
{
    public TestContext TestContext { get; set; } = null!;

    // Full-set replacement writes would erase host exemptions if run without a trusted inventory; SaveAsync must
    // refuse writes when idle, after an initial failure, during an in-flight reload, and after a failed refresh.
    [TestMethod]
    public async Task SaveAsync_WithoutTrustedInventory_NeverWritesExemptionsAsync()
    {
        var service = new FakeLoopbackService();
        using var store = new AppStore(service);

        Assert.IsFalse(store.CanSave);
        Assert.IsFalse(await store.SaveAsync());
        Assert.AreEqual(0, service.SaveCalls);

        service.LoadException = new InvalidOperationException("inventory unavailable");
        await store.ReloadAsync();
        Assert.IsFalse(store.CanSave);
        Assert.IsFalse(await store.SaveAsync());
        Assert.AreEqual(0, service.SaveCalls);

        service.LoadException = null;
        await store.ReloadAsync();
        AssertSingleApp(store).Set(true);
        Assert.IsTrue(store.CanSave);

        var pending = new TaskCompletionSource<AppEnumerationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.LoadHandler = _ => pending.Task;
        var reload = store.ReloadAsync();
        Assert.IsTrue(store.IsLoading);
        Assert.IsFalse(store.CanSave);
        Assert.IsFalse(await store.SaveAsync());
        Assert.AreEqual(0, service.SaveCalls);

        pending.SetResult(new AppEnumerationResult(service.AppSnapshots));
        await reload;

        AssertSingleApp(store).Set(true);
        service.LoadHandler = null;
        service.LoadException = new InvalidOperationException("refresh failed");
        await store.ReloadAsync();

        Assert.IsTrue(store.Apps.IsError);
        Assert.IsFalse(store.CanSave, "retained data after a failed refresh must not advertise an available save.");
        Assert.IsFalse(await store.SaveAsync());
        Assert.AreEqual(0, service.SaveCalls);
    }

    // Baseline-exempt rows sort first and must remain in place while pending toggles are uncommitted, while search
    // matches display and package full names case-insensitively and resets on whitespace.
    [TestMethod]
    public async Task FilteredApps_SearchesCaseInsensitivelyAndKeepsPendingEditsInPlaceAsync()
    {
        var service = new FakeLoopbackService
        {
            AppSnapshots =
            [
                new("first", "Alpha", @"C:\First", "S-1-15-2-1", "AlphaPackage", false),
                new("second", "Beta", @"C:\Second", "S-1-15-2-2", "BetaPackage", true),
            ],
        };
        using var store = new AppStore(service);
        await store.ReloadAsync();

        string[] expectedOrder = ["Beta", "Alpha"];
        CollectionAssert.AreEqual(expectedOrder, store.FilteredApps.Select(static app => app.DisplayName).ToArray());

        store.FilteredApps[1].Set(true);
        CollectionAssert.AreEqual(
            expectedOrder,
            store.FilteredApps.Select(static app => app.DisplayName).ToArray(),
            "a pending toggle must not reorder rows before commit.");

        store.SetFilter("ALPHAPACKAGE");
        Assert.AreEqual("Alpha", store.FilteredApps.Single().DisplayName);

        store.SetFilter("bEtA");
        Assert.AreEqual("Beta", store.FilteredApps.Single().DisplayName);

        store.SetFilter("   ");
        CollectionAssert.AreEqual(expectedOrder, store.FilteredApps.Select(static app => app.DisplayName).ToArray());
    }

    // Overlapping reloads must obey latest-wins semantics so a slower earlier enumeration cannot overwrite newer rows.
    [TestMethod]
    public async Task ReloadAsync_LatestLoadWinsOverSupersededLoadAsync()
    {
        var first = new TaskCompletionSource<AppEnumerationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var latest = new TaskCompletionSource<AppEnumerationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new FakeLoopbackService();
        service.LoadHandler = _ => service.LoadCalls == 1 ? first.Task : latest.Task;
        using var store = new AppStore(service);

        var oldLoad = store.ReloadAsync();
        var newLoad = store.ReloadAsync();
        latest.SetResult(new AppEnumerationResult(
            [new("latest", "Latest app", string.Empty, "S-1-15-2-2", "LatestPackage", false)]));
        await newLoad;

        first.SetResult(new AppEnumerationResult(service.AppSnapshots));
        await oldLoad;

        Assert.AreEqual("Latest app", AssertSingleApp(store).DisplayName);
        Assert.AreEqual(2, service.LoadCalls);
    }

    // Full-set saves must retain hidden exempt SIDs without visible rows and commit baselines only to the snapshot
    // sent to Windows, leaving toggles made mid-save pending.
    [TestMethod]
    public async Task SaveAsync_PreservesHiddenExemptionsAndCommitsOnlyCapturedSnapshotAsync()
    {
        var service = new FakeLoopbackService
        {
            BlockSave = true,
            PreservedExemptSids = ["S-1-15-2-hidden"],
            AppSnapshots =
            [
                new("alpha", "Alpha", @"C:\Alpha", "S-1-15-2-1", "AlphaPackage", false),
                new("beta", "Beta", @"C:\Beta", "S-1-15-2-2", "BetaPackage", false),
            ],
        };
        using var store = new AppStore(service);
        await store.ReloadAsync();

        var alpha = store.Apps.Value!.Items[0];
        var beta = store.Apps.Value.Items[1];
        alpha.Set(true);
        beta.Set(true);

        var save = store.SaveAsync();
        await service.SaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken);
        alpha.Set(false);
        service.ReleaseSave();

        Assert.IsTrue(await save);
        Assert.IsNull(store.SaveError);
        CollectionAssert.AreEquivalent(
            new[] { alpha.Sid, beta.Sid, "S-1-15-2-hidden" },
            service.LastSavedSids.ToArray());

        Assert.IsTrue(beta.BaselineLoopback);
        Assert.IsFalse(beta.IsLoopbackChanged);
        Assert.IsTrue(alpha.BaselineLoopback);
        Assert.IsFalse(alpha.IsLoopback);
        Assert.IsTrue(alpha.IsLoopbackChanged);
        Assert.IsTrue(store.CanSave);
    }

    // While a full-set save is in flight, concurrent save calls must be rejected and reload requests ignored so only
    // one write runs and the rows being committed are not replaced by a stale read.
    [TestMethod]
    public async Task SaveAsync_WhileInFlight_RejectsConcurrentSaveAndIgnoresReloadAsync()
    {
        var service = new FakeLoopbackService { BlockSave = true };
        using var store = new AppStore(service);
        await store.ReloadAsync();
        var row = AssertSingleApp(store);
        row.Set(true);

        var accepted = store.SaveAsync();
        await service.SaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken);

        Assert.IsTrue(store.IsSaving);
        Assert.IsFalse(await store.SaveAsync(), "a rejected concurrent save must not inherit an older success state.");
        await store.ReloadAsync();

        Assert.AreEqual(1, service.SaveCalls);
        Assert.AreEqual(1, service.LoadCalls);
        Assert.IsTrue(AssertSingleApp(store).IsLoopback);

        service.ReleaseSave();
        Assert.IsTrue(await accepted);
        Assert.IsFalse(store.IsSaving);
        Assert.AreEqual(1, service.SaveCalls);
        Assert.IsTrue(AssertSingleApp(store).BaselineLoopback);
    }

    // A failed write must expose SaveError while preserving pending edits and unchanged baselines, then clear the
    // error and commit baselines when a retry succeeds.
    [TestMethod]
    public async Task SaveAsync_WhenWriteFails_RetainsPendingChangesAndRetriesCleanlyAsync()
    {
        var service = new FakeLoopbackService();
        using var store = new AppStore(service);
        await store.ReloadAsync();
        var app = AssertSingleApp(store);
        app.Set(true);

        var failure = new Win32Exception(5, "Access denied");
        service.SaveException = failure;
        Assert.IsFalse(await store.SaveAsync());

        Assert.AreSame(failure, store.SaveError);
        Assert.IsTrue(store.CanSave);
        Assert.IsFalse(app.BaselineLoopback);
        Assert.IsTrue(app.IsLoopback);

        service.SaveException = null;
        Assert.IsTrue(await store.SaveAsync());

        Assert.IsNull(store.SaveError);
        Assert.IsFalse(store.CanSave);
        Assert.IsTrue(app.BaselineLoopback);
        CollectionAssert.AreEqual(new[] { app.Sid }, service.LastSavedSids.ToArray());
    }

    // When both batch FirewallAPI enumeration and PackageManager fallback fail, LoadError must select actionable
    // guidance from the Win32 cause while retaining both concise diagnostic causes, then clear after a successful retry.
    [TestMethod]
    public async Task ReloadAsync_WhenLoadFails_SurfacesActionableErrorAndRecoversOnRetryAsync()
    {
        var fallbackFailure = new COMException("Package query failed", unchecked((int)0x80004005));
        var batchFailure = new Win32Exception(1722, "RPC server unavailable");
        var service = new FakeLoopbackService
        {
            LoadException = new AggregateException(
                "Both FirewallAPI batch enumeration and per-package AppContainer enumeration failed.",
                fallbackFailure,
                batchFailure),
        };
        using var store = new AppStore(service);

        await store.ReloadAsync();

        Assert.IsTrue(store.Apps.IsError);
        var loadError = store.LoadError;
        Assert.IsNotNull(loadError);
        Assert.AreEqual(Resources.LoadErrorFirewallServiceHelp, loadError.Value.Guidance);
        Assert.Contains("COMException", loadError.Value.Details);
        Assert.Contains("0x80004005", loadError.Value.Details);
        Assert.Contains("Win32Exception", loadError.Value.Details);
        Assert.Contains("0x000006BA", loadError.Value.Details);

        service.LoadException = null;
        await store.ReloadAsync();

        Assert.IsNull(store.LoadError);
        AssertSingleApp(store);
        Assert.AreEqual(2, service.LoadCalls);
    }

    // Bulk SelectAll and ResetAll must toggle and revert pending row state against the loaded baseline without
    // modifying baselines directly.
    [TestMethod]
    public async Task SelectAllAndResetAll_ToggleAndRevertPendingStateAgainstBaselineAsync()
    {
        var service = new FakeLoopbackService
        {
            AppSnapshots =
            [
                new("first", "First app", @"C:\First", "S-1-15-2-1", "First_1.0.0.0_x64__test", false),
                new("second", "Second app", @"C:\Second", "S-1-15-2-2", "Second_1.0.0.0_x64__test", true),
            ],
        };
        using var store = new AppStore(service);
        await store.ReloadAsync();

        var first = store.Apps.Value!.Items[0];
        var second = store.Apps.Value.Items[1];
        Assert.IsTrue(store.CanSelectAll);
        Assert.IsFalse(store.CanSave);

        store.SelectAll();

        Assert.IsTrue(first.IsLoopback);
        Assert.IsTrue(second.IsLoopback);
        Assert.IsFalse(first.BaselineLoopback);
        Assert.IsTrue(second.BaselineLoopback);
        Assert.IsFalse(store.CanSelectAll);
        Assert.IsTrue(store.CanSave);

        store.ResetAll();

        Assert.IsFalse(first.IsLoopback);
        Assert.IsTrue(second.IsLoopback);
        Assert.IsTrue(store.CanSelectAll);
        Assert.IsFalse(store.CanSave);
    }

    private static AppItemStore AssertSingleApp(AppStore store)
    {
        Assert.IsTrue(store.Apps.IsSuccess);
        Assert.HasCount(1, store.Apps.Value!.Items);
        return store.Apps.Value.Items[0];
    }

    private sealed class FakeLoopbackService : ILoopbackService
    {
        private readonly TaskCompletionSource _releaseSave =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int LoadCalls { get; private set; }

        public int SaveCalls { get; private set; }

        public bool BlockSave { get; init; }

        public Exception? LoadException { get; set; }

        public Func<CancellationToken, Task<AppEnumerationResult>>? LoadHandler { get; set; }

        public Exception? SaveException { get; set; }

        public IReadOnlyList<AppContainerInfo> AppSnapshots { get; init; } =
        [
            new("test", "Test app", @"C:\Test", "S-1-15-2-1", "Test_1.0.0.0_x64__test", false),
        ];

        public IReadOnlyList<string> LastSavedSids { get; private set; } = [];

        public IReadOnlyList<string> PreservedExemptSids { get; init; } = [];

        public TaskCompletionSource SaveStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<AppEnumerationResult> GetAppsAsync(CancellationToken cancellationToken)
        {
            LoadCalls++;
            if (LoadHandler is not null)
            {
                return LoadHandler(cancellationToken);
            }

            if (LoadException is not null)
            {
                return Task.FromException<AppEnumerationResult>(LoadException);
            }

            return Task.FromResult(new AppEnumerationResult(
                AppSnapshots,
                PreservedExemptSids,
                AppEnumerationDiagnostics.None));
        }

        public async Task SetExemptionsAsync(
            IReadOnlyList<string> exemptSids,
            CancellationToken cancellationToken)
        {
            SaveCalls++;
            LastSavedSids = [.. exemptSids];
            SaveStarted.TrySetResult();
            if (BlockSave)
            {
                await _releaseSave.Task.WaitAsync(cancellationToken);
            }

            if (SaveException is not null)
            {
                throw SaveException;
            }
        }

        public void ReleaseSave() => _releaseSave.TrySetResult();
    }
}
