// Copyright (c) Richasy. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LoopbackManager.Shell.Loopback;

/// <summary>
/// NativeAOT-safe Win32 P/Invoke declarations, blittable FirewallAPI structures, and SID/display-name helpers.
/// </summary>
internal static partial class NativeMethods
{
    internal const uint ErrorSuccess = 0;
    internal const uint NetisoFlagsNone = 0;
    internal const uint NetisoFlagForceComputeBinaries = 0x1;
    internal const uint RpcXNullRefPointer = 1780;

    // Converts a native SID pointer to its string form. ConvertSidToStringSidW LocalAlloc's the string, so it is copied
    // out and freed.
    internal static string SidToString(IntPtr sid, string source)
    {
        if (sid == IntPtr.Zero)
        {
            throw new InvalidDataException($"NetworkIsolation returned a null SID for {source}.");
        }

        if (!ConvertSidToStringSidW(sid, out var stringSid))
        {
            var error = Marshal.GetLastPInvokeError();
            throw CreateWin32Exception(
                unchecked((uint)error),
                $"{nameof(ConvertSidToStringSidW)} for {source}");
        }

        try
        {
            return Marshal.PtrToStringUni(stringSid)
                ?? throw new InvalidDataException($"ConvertSidToStringSidW returned no value for {source}.");
        }
        finally
        {
            if (stringSid != IntPtr.Zero)
            {
                _ = LocalFree(stringSid);
            }
        }
    }

    internal static IntPtr StringToSid(string sid)
    {
        if (!ConvertStringSidToSidW(sid, out var sidPtr))
        {
            var error = Marshal.GetLastPInvokeError();
            throw CreateWin32Exception(
                unchecked((uint)error),
                $"{nameof(ConvertStringSidToSidW)} for '{sid}'");
        }

        return sidPtr != IntPtr.Zero
            ? sidPtr
            : throw new InvalidDataException($"ConvertStringSidToSidW returned no SID for '{sid}'.");
    }

    internal static string DeriveAppContainerSid(string appContainerName)
    {
        var sidPtr = IntPtr.Zero;
        var result = DeriveAppContainerSidFromAppContainerName(appContainerName, ref sidPtr);
        if (result != 0)
        {
            throw new COMException(
                $"DeriveAppContainerSidFromAppContainerName failed for '{appContainerName}' (0x{unchecked((uint)result):X8}).",
                result);
        }

        if (sidPtr == IntPtr.Zero)
        {
            throw new InvalidDataException(
                $"DeriveAppContainerSidFromAppContainerName returned no SID for '{appContainerName}'.");
        }

        try
        {
            return SidToString(sidPtr, $"the AppContainer '{appContainerName}'");
        }
        finally
        {
            _ = FreeSid(sidPtr);
        }
    }

    // Resolves an "@{package?ms-resource://…}" indirect display name to its localized string; a plain name is returned
    // as-is.
    internal static string ResolveDisplayName(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        if (raw[0] != '@')
        {
            return raw;
        }

        var buffer = new char[1024];
        if (SHLoadIndirectString(raw, buffer, (uint)buffer.Length, IntPtr.Zero) == 0)
        {
            var end = Array.IndexOf(buffer, '\0');
            return new string(buffer, 0, end < 0 ? buffer.Length : end);
        }

        return raw;
    }

    internal static Win32Exception CreateWin32Exception(uint error, string operation)
    {
        var nativeError = unchecked((int)error);
        var systemMessage = new Win32Exception(nativeError).Message;
        return new Win32Exception(nativeError, $"{operation} failed: {systemMessage} (0x{error:X8}).");
    }

    [LibraryImport("FirewallAPI.dll")]
    internal static partial uint NetworkIsolationEnumAppContainers(uint flags, ref uint count, ref IntPtr appContainers);

    [LibraryImport("FirewallAPI.dll")]
    internal static partial uint NetworkIsolationGetAppContainerConfig(ref uint count, ref IntPtr appContainerSids);

    [LibraryImport("FirewallAPI.dll")]
    internal static partial uint NetworkIsolationSetAppContainerConfig(uint count, [In] SID_AND_ATTRIBUTES[] appContainerSids);

    [LibraryImport("FirewallAPI.dll")]
    internal static partial void NetworkIsolationFreeAppContainers(IntPtr appContainers);

    [LibraryImport("kernel32.dll")]
    internal static partial IntPtr LocalFree(IntPtr handle);

    [LibraryImport("kernel32.dll")]
    internal static partial IntPtr GetProcessHeap();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool HeapFree(IntPtr heap, uint flags, IntPtr memory);

    [LibraryImport("userenv.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int DeriveAppContainerSidFromAppContainerName(
        string appContainerName,
        ref IntPtr appContainerSid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertSidToStringSidW(IntPtr sid, out IntPtr stringSid);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSidToSidW(string stringSid, out IntPtr sid);

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHLoadIndirectString(string source, [Out] char[] outBuffer, uint charCount, IntPtr reserved);

    [LibraryImport("advapi32.dll")]
    private static partial IntPtr FreeSid(IntPtr sid);

    // Blittable mirrors of the FirewallAPI structs: every LPWStr field is an IntPtr (read with PtrToStringUni), so the
    // whole struct is blittable and PtrToStructure needs no marshaller — the NativeAOT-safe shape.
    [StructLayout(LayoutKind.Sequential)]
    internal struct SID_AND_ATTRIBUTES
    {
        public IntPtr Sid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct INET_FIREWALL_AC_CAPABILITIES
    {
        public uint Count;
        public IntPtr Capabilities;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct INET_FIREWALL_AC_BINARIES
    {
        public uint Count;
        public IntPtr Binaries;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct INET_FIREWALL_APP_CONTAINER
    {
        public IntPtr appContainerSid;
        public IntPtr userSid;
        public IntPtr appContainerName;
        public IntPtr displayName;
        public IntPtr description;
        public INET_FIREWALL_AC_CAPABILITIES capabilities;
        public INET_FIREWALL_AC_BINARIES binaries;
        public IntPtr workingDirectory;
        public IntPtr packageFullName;
    }
}
