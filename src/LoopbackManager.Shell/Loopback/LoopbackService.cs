// Copyright (c) Richasy. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LoopbackManager.Shell.Loopback;

/// <summary>
/// Orchestrates AppContainer enumeration (FirewallAPI batch with retry and per-package fallback) and full-set loopback
/// exemption updates off the UI thread.
/// </summary>
internal sealed class LoopbackService : ILoopbackService
{
    private readonly Func<IReadOnlySet<string>> _getExemptSids;
    private readonly Func<IReadOnlySet<string>, CancellationToken, (AppEnumerationResult? Result, Win32Exception? Failure)> _tryGetAppsFromFirewall;
    private readonly Func<IReadOnlySet<string>, Win32Exception, CancellationToken, AppEnumerationResult> _getAppsFromPackages;
    private readonly Action<IReadOnlyList<string>> _setExemptions;

    public LoopbackService()
        : this(
            ExemptionConfig.GetExemptSids,
            TryGetAppsFromFirewall,
            PackageInventory.GetApps,
            ExemptionConfig.SetExemptions)
    {
    }

    internal LoopbackService(
        Func<IReadOnlySet<string>> getExemptSids,
        Func<IReadOnlySet<string>, CancellationToken, (AppEnumerationResult? Result, Win32Exception? Failure)> tryGetAppsFromFirewall,
        Func<IReadOnlySet<string>, Win32Exception, CancellationToken, AppEnumerationResult> getAppsFromPackages,
        Action<IReadOnlyList<string>> setExemptions)
    {
        _getExemptSids = getExemptSids;
        _tryGetAppsFromFirewall = tryGetAppsFromFirewall;
        _getAppsFromPackages = getAppsFromPackages;
        _setExemptions = setExemptions;
    }

    /// <inheritdoc/>
    public Task<AppEnumerationResult> GetAppsAsync(CancellationToken cancellationToken)
        => Task.Run(() => GetApps(cancellationToken), cancellationToken);

    /// <inheritdoc/>
    public Task SetExemptionsAsync(IReadOnlyList<string> exemptSids, CancellationToken cancellationToken)
        => Task.Run(() => _setExemptions(exemptSids), cancellationToken);

    internal static AppEnumerationResult CreateEnumerationResult(
        IReadOnlyList<AppContainerInfo> apps,
        IReadOnlySet<string> exempt,
        AppEnumerationDiagnostics diagnostics)
    {
        var visibleSids = apps.Select(static app => app.Sid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<string> preservedExemptSids =
        [
            .. exempt
                .Where(sid => !visibleSids.Contains(sid))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase),
        ];
        return new AppEnumerationResult(apps, preservedExemptSids, diagnostics);
    }

    private AppEnumerationResult GetApps(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var exempt = _getExemptSids();
        cancellationToken.ThrowIfCancellationRequested();
        var (result, batchFailure) = _tryGetAppsFromFirewall(exempt, cancellationToken);
        if (result is not null)
        {
            return result;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return _getAppsFromPackages(exempt, batchFailure!, cancellationToken);
    }

    private static (AppEnumerationResult? Result, Win32Exception? Failure) TryGetAppsFromFirewall(
        IReadOnlySet<string> exempt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        uint count = 0;
        var appsPtr = IntPtr.Zero;
        var enumResult = NativeMethods.NetworkIsolationEnumAppContainers(
            NativeMethods.NetisoFlagsNone,
            ref count,
            ref appsPtr);
        if (enumResult == NativeMethods.RpcXNullRefPointer && appsPtr == IntPtr.Zero)
        {
            // Retry once with freshly computed binary metadata, as Microsoft's WFPSampler does. This is best-effort;
            // per-package enumeration below remains the recovery path if the batch RPC still fails.
            count = 0;
            enumResult = NativeMethods.NetworkIsolationEnumAppContainers(
                NativeMethods.NetisoFlagForceComputeBinaries,
                ref count,
                ref appsPtr);
        }

        if (enumResult != NativeMethods.ErrorSuccess)
        {
            if (appsPtr != IntPtr.Zero)
            {
                NativeMethods.NetworkIsolationFreeAppContainers(appsPtr);
            }

            return (
                null,
                NativeMethods.CreateWin32Exception(enumResult, nameof(NativeMethods.NetworkIsolationEnumAppContainers)));
        }

        if (appsPtr == IntPtr.Zero)
        {
            return count == 0
                ? (CreateEnumerationResult([], exempt, AppEnumerationDiagnostics.None), null)
                : throw new InvalidDataException(
                    "NetworkIsolationEnumAppContainers returned entries without an AppContainer buffer.");
        }

        var apps = new List<AppContainerInfo>((int)count);
        var visibleSids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skippedCount = 0;
        try
        {
            var stride = Marshal.SizeOf<NativeMethods.INET_FIREWALL_APP_CONTAINER>();
            var cursor = appsPtr;
            for (uint i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var entryPtr = cursor;
                cursor = IntPtr.Add(cursor, stride);

                try
                {
                    var app = Marshal.PtrToStructure<NativeMethods.INET_FIREWALL_APP_CONTAINER>(entryPtr);
                    if (TryCreateFirewallApp(app, exempt, out var info) && visibleSids.Add(info.Sid))
                    {
                        apps.Add(info);
                    }
                }
                catch (Exception ex) when (IsRecoverableFirewallEntryError(ex))
                {
                    skippedCount++;
                }
            }
        }
        finally
        {
            NativeMethods.NetworkIsolationFreeAppContainers(appsPtr);
        }

        return (
            CreateEnumerationResult(apps, exempt, new AppEnumerationDiagnostics(false, skippedCount, null)),
            null);
    }

    private static bool TryCreateFirewallApp(
        NativeMethods.INET_FIREWALL_APP_CONTAINER app,
        IReadOnlySet<string> exempt,
        out AppContainerInfo info)
    {
        var workingDirectory = Marshal.PtrToStringUni(app.workingDirectory) ?? string.Empty;
        if (app.appContainerSid == IntPtr.Zero || string.IsNullOrEmpty(workingDirectory))
        {
            info = null!;
            return false;
        }

        var sid = NativeMethods.SidToString(app.appContainerSid, "an enumerated AppContainer");
        var packageFullName = Marshal.PtrToStringUni(app.packageFullName) ?? string.Empty;
        var displayName = NativeMethods.ResolveDisplayName(Marshal.PtrToStringUni(app.displayName));
        if (string.IsNullOrEmpty(displayName))
        {
            displayName = packageFullName;
        }

        info = new AppContainerInfo(
            Marshal.PtrToStringUni(app.appContainerName) ?? string.Empty,
            displayName,
            workingDirectory,
            sid,
            packageFullName,
            exempt.Contains(sid));
        return true;
    }

    private static bool IsRecoverableFirewallEntryError(Exception ex)
        => ex is Win32Exception or InvalidDataException or ArgumentException;
}
