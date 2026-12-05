// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.Loopback;
using Sprout.Reactive;

namespace LoopbackManager.Shell.State;

/// <summary>
/// Owns inventory loading, filtering, and full-set saves. Loads are latest-wins; saves are serialized against loads
/// and commit only the captured row values. The injected service keeps system writes outside presentation logic.
/// </summary>
[Store]
public sealed partial class AppStore
{
    private readonly ILoopbackService _service;
    private readonly LatestOperation<AppLoadSnapshot> _load;
    private readonly DroppableOperation<IReadOnlyList<SavedAppState>> _save;

    /// <summary>The search keyword the list is filtered by — externally read-only, set via <see cref="SetFilter"/>.</summary>
    public partial string Filter { get; private set; }

    /// <summary>Creates the store over an injected loopback service.</summary>
    /// <param name="service">The loopback domain surface (a real Win32 impl in the app, a fake in a test).</param>
    /// <param name="scheduler">The optional home-thread scheduler used to marshal async state transitions; omit for synchronous headless tests.</param>
    public AppStore(ILoopbackService service, IScheduler? scheduler = null)
    {
        _service = service;
        Filter = string.Empty;
        _load = scheduler is null
            ? new LatestOperation<AppLoadSnapshot>(LoadAppsAsync, Lifetime)
            : new LatestOperation<AppLoadSnapshot>(LoadAppsAsync, scheduler, Lifetime);
        _save = scheduler is null
            ? new DroppableOperation<IReadOnlyList<SavedAppState>>(SaveExemptionsAsync, Lifetime)
            : new DroppableOperation<IReadOnlyList<SavedAppState>>(SaveExemptionsAsync, scheduler, Lifetime);
    }

    /// <summary>The loaded app rows — Idle → Loading → Success(rows) / Error. Render with the four phases.</summary>
    public AsyncValue<AppLoadSnapshot> Apps => _load.State;

    /// <summary>Localized guidance and details for the current load error, or <see langword="null"/> when not in error.</summary>
    public LoadError? LoadError => Apps.Error is { } error ? State.LoadError.From(error) : null;

    /// <summary>Whether a load is in flight.</summary>
    public bool IsLoading => Apps.IsLoading;

    /// <summary>Whether a save is in flight.</summary>
    public bool IsSaving => _save.State.IsLoading;

    /// <summary>The error from the latest failed save attempt, or <see langword="null"/> when idle, saving, or succeeded.</summary>
    public Exception? SaveError => _save.State.Error;

    /// <summary>Whether loading succeeded in best-effort mode and the UI should disclose that some data may be absent.</summary>
    public bool HasPartialLoadWarning => Apps.IsSuccess && Apps.Value?.Diagnostics.IsPartial == true;

    /// <summary>Whether the current successful inventory has pending changes (enables Save / Reset).</summary>
    public bool CanSave => Apps.IsSuccess && (Apps.Value?.Items.Any(a => a.IsLoopbackChanged) ?? false);

    /// <summary>Whether any row is not yet exempt (enables Select-all).</summary>
    public bool CanSelectAll => Apps.Value?.Items.Any(a => !a.IsLoopback) ?? false;

    /// <summary>
    /// Loads (or reloads) the app list; a new reload cancels a previous in-flight one (latest-wins). Reload is ignored
    /// while a save is applying its full-set replacement so the list cannot be replaced with a stale concurrent read.
    /// </summary>
    /// <returns>A task that completes when the load settles.</returns>
    public Task ReloadAsync() => _save.IsRunning ? Task.CompletedTask : _load.Run();

    /// <summary>Sets the search keyword (re-filters <see cref="FilteredApps"/> reactively).</summary>
    /// <param name="keyword">The new search keyword.</param>
    public void SetFilter(string keyword) => Filter = keyword;

    /// <summary>Marks every row as exempt (the "select all" action).</summary>
    public void SelectAll()
    {
        foreach (var app in Apps.Value?.Items ?? [])
        {
            app.Set(true);
        }
    }

    /// <summary>Reverts every row's pending toggle to its saved baseline (the "reset all" action).</summary>
    public void ResetAll()
    {
        foreach (var app in Apps.Value?.Items ?? [])
        {
            app.Reset();
        }
    }

    /// <summary>
    /// Saves the current exemption set; ignored if a save is already in flight (no double-submit). On success, each
    /// saved snapshot baseline is committed after the operation's terminal state reaches its home scheduler, so signal
    /// writes stay on the UI thread in the app (or inline on the test thread without a scheduler).
    /// </summary>
    /// <returns><see langword="true"/> only when this invocation saved successfully; <see langword="false"/> when rejected or failed.</returns>
    public async Task<bool> SaveAsync()
    {
        // NetworkIsolationSetAppContainerConfig replaces the entire set. Never write without a trusted inventory.
        if (!Apps.IsSuccess || _save.IsRunning || _load.IsRunning)
        {
            return false;
        }

        await _save.Run();
        if (_save.State.IsSuccess && _save.State.Value is { } saved)
        {
            foreach (var entry in saved)
            {
                entry.App.Commit(entry.IsLoopback);
            }

            return true;
        }

        return false;
    }

    // Filtering and sorting are shared by list rendering and the empty state. Pending toggles do not change order.
    [Computed]
    private IReadOnlyList<AppItemStore> ComputeFilteredApps()
    {
        var all = Apps.Value?.Items ?? [];
        var filter = Filter;
        var filtered = string.IsNullOrWhiteSpace(filter)
            ? all
            : all.Where(a => a.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || a.PackageFullName.Contains(filter, StringComparison.OrdinalIgnoreCase));
        return [.. filtered
            .OrderByDescending(a => a.BaselineLoopback)
            .ThenBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase)];
    }

    // The latest-wins load work: fetch the snapshots and wrap each in a per-row store.
    private async Task<AppLoadSnapshot> LoadAppsAsync(CancellationToken cancellationToken)
    {
        var result = await _service.GetAppsAsync(cancellationToken);
        return new AppLoadSnapshot(
            [.. result.Apps.Select(static info => new AppItemStore(info))],
            result.PreservedExemptSids,
            result.Diagnostics);
    }

    // The droppable save work: push the whole exempt set (a full replace). Baseline commit happens in SaveAsync after
    // the run settles, not here, so the signal writes are not on a background continuation.
    private async Task<IReadOnlyList<SavedAppState>> SaveExemptionsAsync(CancellationToken cancellationToken)
    {
        var loaded = Apps.Value;
        IReadOnlyList<SavedAppState> snapshot = [.. (loaded?.Items ?? []).Select(static app => new SavedAppState(app, app.IsLoopback))];
        IReadOnlyList<string> exemptSids = [.. snapshot
            .Where(static saved => saved.IsLoopback)
            .Select(static saved => saved.App.Sid)
            .Concat(loaded?.PreservedExemptSids ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)];
        await _service.SetExemptionsAsync(exemptSids, cancellationToken);
        return snapshot;
    }

    private readonly record struct SavedAppState(AppItemStore App, bool IsLoopback);
}

/// <summary>The store-owned rows and their enumeration/save-safety metadata.</summary>
/// <param name="Items">Reactive per-app rows.</param>
/// <param name="PreservedExemptSids">Exempt SIDs that have no editable row.</param>
/// <param name="Diagnostics">Non-fatal enumeration diagnostics.</param>
public sealed record AppLoadSnapshot(
    IReadOnlyList<AppItemStore> Items,
    IReadOnlyList<string> PreservedExemptSids,
    AppEnumerationDiagnostics Diagnostics);
