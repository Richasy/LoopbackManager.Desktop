// Copyright (c) Richasy. All rights reserved.

using System.Runtime.InteropServices;
using Windows.System;

namespace LoopbackManager.Shell.Platform;

internal static class FolderLauncher
{
    /// <summary>
    /// Opens an existing local directory in File Explorer, ignoring missing paths or platform launch rejections.
    /// </summary>
    /// <param name="path">The directory path to open.</param>
    public static void Open(string path)
    {
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
        {
            return;
        }

        _ = LaunchFolderAsync(path);
    }

    private static async Task LaunchFolderAsync(string path)
    {
        try
        {
            _ = await Launcher.LaunchFolderPathAsync(path).AsTask();
        }
        catch (COMException)
        {
        }
    }
}
