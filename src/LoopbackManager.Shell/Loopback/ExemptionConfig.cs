// Copyright (c) Richasy. All rights reserved.

using System.Runtime.InteropServices;

namespace LoopbackManager.Shell.Loopback;

/// <summary>
/// Reads and replaces the Windows loopback-exemption SID set via FirewallAPI configuration calls.
/// </summary>
internal static class ExemptionConfig
{
    public static HashSet<string> GetExemptSids()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        uint count = 0;
        var configPtr = IntPtr.Zero;
        var result = NativeMethods.NetworkIsolationGetAppContainerConfig(ref count, ref configPtr);
        if (result != NativeMethods.ErrorSuccess)
        {
            throw NativeMethods.CreateWin32Exception(result, nameof(NativeMethods.NetworkIsolationGetAppContainerConfig));
        }

        if (configPtr == IntPtr.Zero)
        {
            return count == 0
                ? set
                : throw new InvalidDataException(
                    "NetworkIsolationGetAppContainerConfig returned entries without a configuration buffer.");
        }

        try
        {
            var stride = Marshal.SizeOf<NativeMethods.SID_AND_ATTRIBUTES>();
            var cursor = configPtr;
            for (uint i = 0; i < count; i++)
            {
                var entry = Marshal.PtrToStructure<NativeMethods.SID_AND_ATTRIBUTES>(cursor);
                cursor = IntPtr.Add(cursor, stride);
                if (entry.Sid == IntPtr.Zero)
                {
                    continue;
                }

                var sid = NativeMethods.SidToString(entry.Sid, "the loopback exemption configuration");
                _ = set.Add(sid);
            }
        }
        finally
        {
            FreeAppContainerConfig(configPtr, count);
        }

        return set;
    }

    public static void SetExemptions(IReadOnlyList<string> exemptSids)
    {
        var desired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sid in exemptSids)
        {
            if (string.IsNullOrWhiteSpace(sid))
            {
                throw new InvalidOperationException("The loopback exemption set contains an invalid SID.");
            }

            _ = desired.Add(sid);
        }

        var entries = new NativeMethods.SID_AND_ATTRIBUTES[desired.Count];
        var allocated = new List<IntPtr>(desired.Count);
        try
        {
            var index = 0;
            foreach (var sid in desired)
            {
                var sidPtr = NativeMethods.StringToSid(sid);
                allocated.Add(sidPtr);
                entries[index++] = new NativeMethods.SID_AND_ATTRIBUTES { Sid = sidPtr, Attributes = 0 };
            }

            // A full-set replace: passing the complete exempt list (count 0 clears every exemption).
            var result = NativeMethods.NetworkIsolationSetAppContainerConfig((uint)entries.Length, entries);
            if (result != NativeMethods.ErrorSuccess)
            {
                throw NativeMethods.CreateWin32Exception(result, nameof(NativeMethods.NetworkIsolationSetAppContainerConfig));
            }
        }
        finally
        {
            foreach (var sidPtr in allocated)
            {
                _ = NativeMethods.LocalFree(sidPtr);
            }
        }
    }

    // NetworkIsolationGetAppContainerConfig allocates each SID and the outer array from the process heap.
    private static void FreeAppContainerConfig(IntPtr configPtr, uint count)
    {
        var processHeap = NativeMethods.GetProcessHeap();
        if (processHeap == IntPtr.Zero)
        {
            return;
        }

        var stride = Marshal.SizeOf<NativeMethods.SID_AND_ATTRIBUTES>();
        var cursor = configPtr;
        for (uint i = 0; i < count; i++)
        {
            var entry = Marshal.PtrToStructure<NativeMethods.SID_AND_ATTRIBUTES>(cursor);
            cursor = IntPtr.Add(cursor, stride);
            if (entry.Sid != IntPtr.Zero)
            {
                _ = NativeMethods.HeapFree(processHeap, 0, entry.Sid);
            }
        }

        _ = NativeMethods.HeapFree(processHeap, 0, configPtr);
    }
}
