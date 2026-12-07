// Copyright (c) Richasy. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace LoopbackManager.Shell.Loopback;

/// <summary>
/// Fallback per-package AppContainer enumeration via <see cref="PackageManager"/> when FirewallAPI batch enumeration
/// fails.
/// </summary>
internal static class PackageInventory
{
    public static AppEnumerationResult GetApps(
        IReadOnlySet<string> exempt,
        Win32Exception batchFailure,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var apps = new List<AppContainerInfo>();
        var visibleSids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skippedCount = 0;

        try
        {
            var packages = new PackageManager()
                .FindPackagesForUserWithPackageTypes(string.Empty, PackageTypes.Main);
            foreach (var package in packages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (TryCreatePackageApp(package, exempt, out var info) && visibleSids.Add(info.Sid))
                    {
                        apps.Add(info);
                    }
                }
                catch (Exception ex) when (IsRecoverablePackageEntryError(ex))
                {
                    skippedCount++;
                }
            }
        }
        catch (Exception fallbackFailure) when (fallbackFailure is COMException or UnauthorizedAccessException or FileNotFoundException)
        {
            throw new AggregateException(
                "Both FirewallAPI batch enumeration and per-package AppContainer enumeration failed.",
                fallbackFailure,
                batchFailure);
        }

        return LoopbackService.CreateEnumerationResult(
            apps,
            exempt,
            new AppEnumerationDiagnostics(
                true,
                skippedCount,
                $"{batchFailure.GetType().Name}: {batchFailure.Message}"));
    }

    private static bool TryCreatePackageApp(
        Package package,
        IReadOnlySet<string> exempt,
        out AppContainerInfo info)
    {
        var familyName = package.Id.FamilyName;
        var packageFullName = package.Id.FullName;
        var workingDirectory = package.InstalledLocation?.Path ?? string.Empty;
        if (string.IsNullOrWhiteSpace(familyName) || string.IsNullOrWhiteSpace(workingDirectory))
        {
            info = null!;
            return false;
        }

        var sid = NativeMethods.DeriveAppContainerSid(familyName);
        var displayName = NativeMethods.ResolveDisplayName(package.DisplayName);
        if (string.IsNullOrEmpty(displayName))
        {
            displayName = string.IsNullOrEmpty(package.Id.Name) ? packageFullName : package.Id.Name;
        }

        info = new AppContainerInfo(
            familyName,
            displayName,
            workingDirectory,
            sid,
            packageFullName,
            exempt.Contains(sid));
        return true;
    }

    private static bool IsRecoverablePackageEntryError(Exception ex)
        => ex is COMException
            or UnauthorizedAccessException
            or Win32Exception
            or IOException
            or InvalidDataException
            or ArgumentException
            or InvalidOperationException;
}
