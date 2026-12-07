// Copyright (c) Richasy. All rights reserved.

using Microsoft.Windows.Storage;

namespace LoopbackManager.Shell.Platform;

internal static class SettingsToolkit
{
    /// <summary>
    /// Read local setting.
    /// </summary>
    /// <param name="settingName">Setting name.</param>
    /// <param name="defaultValue">Default value provided when the setting does not exist.</param>
    /// <returns>Setting value obtained.</returns>
    public static string ReadLocalSetting(string settingName, string defaultValue)
    {
        var values = GetSettingContainer().Values;
        return values.TryGetValue(settingName, out var value) && value is string text ? text : defaultValue;
    }

    /// <summary>
    /// Write local setting.
    /// </summary>
    /// <param name="settingName">Setting name.</param>
    /// <param name="value">Setting value.</param>
    public static void WriteLocalSetting(string settingName, string value)
        => GetSettingContainer().Values[settingName] = value;

    private static ApplicationDataContainer GetSettingContainer()
    {
        var appData = Sprout.PackageIdentity.IsPackaged
            ? ApplicationData.GetDefault()
            : ApplicationData.GetForUnpackaged("Richasy", "LoopbackManager");
        return appData.LocalSettings.CreateContainer("v1", ApplicationDataCreateDisposition.Always);
    }
}
