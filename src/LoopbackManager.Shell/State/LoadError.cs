// Copyright (c) Richasy. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security;

namespace LoopbackManager.Shell.State;

/// <summary>
/// Localized recovery guidance and diagnostic details for a failed app-list load.
/// </summary>
/// <param name="Guidance">Localized recovery guidance matched to the actionable cause.</param>
/// <param name="Details">Concise diagnostic details including exception type, message, and error code.</param>
public readonly record struct LoadError(string Guidance, string Details)
{
    internal static LoadError From(Exception error)
    {
        var (guidance, primary) = ResolveGuidance(error);
        return new(guidance, FormatDetails(error, primary));
    }

    private static (string Guidance, Exception Primary) ResolveGuidance(Exception error)
    {
        foreach (var candidate in Enumerate(error))
        {
            if (TryGetGuidance(candidate) is { } guidance)
            {
                return (guidance, candidate);
            }
        }

        return (Resources.LoadErrorUnknownHelp, error);
    }

    private static string? TryGetGuidance(Exception error)
    {
        if (error is Win32Exception win32)
        {
            return TryGetNativeGuidance(win32.NativeErrorCode);
        }

        if (error is ExternalException external && TryGetWin32Code(external.ErrorCode, out var nativeError))
        {
            return TryGetNativeGuidance(nativeError);
        }

        return error switch
        {
            UnauthorizedAccessException or SecurityException => Resources.LoadErrorAccessDeniedHelp,
            DllNotFoundException or EntryPointNotFoundException or BadImageFormatException
                => Resources.LoadErrorMissingComponentHelp,
            PlatformNotSupportedException => Resources.LoadErrorUnsupportedSystemHelp,
            InvalidDataException => Resources.LoadErrorInvalidConfigurationHelp,
            OutOfMemoryException => Resources.LoadErrorResourceExhaustedHelp,
            _ => null,
        };
    }

    private static string? TryGetNativeGuidance(int error) => error switch
    {
        5 => Resources.LoadErrorAccessDeniedHelp,
        8 or 14 => Resources.LoadErrorResourceExhaustedHelp,
        13 or 1336 or 1337 or 1338 or 1780 => Resources.LoadErrorInvalidConfigurationHelp,
        50 or 87 or 120 => Resources.LoadErrorUnsupportedSystemHelp,
        126 or 127 or 193 => Resources.LoadErrorMissingComponentHelp,
        1058 or 1060 or 1062 or 1068 or 1075 or 1722 or 1753 => Resources.LoadErrorFirewallServiceHelp,
        _ => null,
    };

    private static IEnumerable<Exception> Enumerate(Exception error)
    {
        yield return error;

        if (error is AggregateException aggregate)
        {
            foreach (var inner in aggregate.Flatten().InnerExceptions)
            {
                foreach (var candidate in Enumerate(inner))
                {
                    yield return candidate;
                }
            }
        }
        else if (error.InnerException is { } inner)
        {
            foreach (var candidate in Enumerate(inner))
            {
                yield return candidate;
            }
        }
    }

    private static string FormatDetails(Exception root, Exception primary)
    {
        if (root is AggregateException aggregate)
        {
            var causes = aggregate.Flatten().InnerExceptions;
            if (causes.Count > 1)
            {
                return string.Join("; ", causes.Select(FormatSingle));
            }

            if (causes.Count == 1 && ReferenceEquals(primary, root))
            {
                return FormatSingle(causes[0]);
            }
        }

        return FormatSingle(primary);
    }

    private static string FormatSingle(Exception error)
    {
        var message = string.IsNullOrWhiteSpace(error.Message) ? error.GetType().Name : error.Message.Trim();
        if (error is Win32Exception win32 && !message.Contains("0x", StringComparison.OrdinalIgnoreCase))
        {
            message = $"{message} (0x{unchecked((uint)win32.NativeErrorCode):X8})";
        }
        else if (error is ExternalException external && !message.Contains("0x", StringComparison.OrdinalIgnoreCase))
        {
            message = $"{message} (HRESULT 0x{unchecked((uint)external.ErrorCode):X8})";
        }

        return $"{error.GetType().Name}: {message}";
    }

    private static bool TryGetWin32Code(int hresult, out int error)
    {
        var value = unchecked((uint)hresult);
        if ((value & 0xFFFF0000u) == 0x80070000u)
        {
            error = (int)(value & 0xFFFFu);
            return true;
        }

        error = 0;
        return false;
    }
}
