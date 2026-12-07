// Copyright (c) Richasy. All rights reserved.

namespace LoopbackManager.Shell.Loopback;

/// <summary>
/// The UI-free loopback domain surface — enumerates AppContainers with their current exemption state and replaces
/// the whole exemption set. Injected so callers can be tested without touching Win32 interop or OS state.
/// </summary>
public interface ILoopbackService
{
    /// <summary>Enumerates every AppContainer on the system with its current loopback-exemption state.</summary>
    /// <param name="cancellationToken">Cancelled on a superseding reload or the store's disposal.</param>
    /// <returns>The visible AppContainers, hidden exemptions to preserve, and any non-fatal diagnostics.</returns>
    Task<AppEnumerationResult> GetAppsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Sets the <b>entire</b> loopback-exemption set to exactly <paramref name="exemptSids"/>. The underlying Win32
    /// <c>NetworkIsolationSetAppContainerConfig</c> is a <b>full replace</b>, not an incremental add/remove — a SID
    /// absent from the list is left un-exempt.
    /// </summary>
    /// <param name="exemptSids">The string SIDs that should be exempt after the call.</param>
    /// <param name="cancellationToken">Cancelled on the store's disposal.</param>
    /// <returns>A task that completes when the set is applied.</returns>
    Task SetExemptionsAsync(IReadOnlyList<string> exemptSids, CancellationToken cancellationToken);
}
