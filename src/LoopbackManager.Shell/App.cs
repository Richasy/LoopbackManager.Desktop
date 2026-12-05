// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.Platform;
using LoopbackManager.Shell.State;
using Sprout;

namespace LoopbackManager.Shell;

/// <summary>
/// Opens the system-themed window, synchronizes UI language and RTL direction, and restores the last window placement.
/// </summary>
public sealed class App : Application
{
    private const string WindowPlacementSetting = "WindowPlacement";

    private Window _window = null!;
    private string? _explicitLanguage;

    /// <inheritdoc/>
    protected override void OnLaunched(LaunchEventArgs e)
    {
        _explicitLanguage = AppLanguages.TryParseLanguageArgument(e.Arguments);
        var initialLanguage = AppLanguages.Apply(_explicitLanguage ?? SystemLanguage);

        var lastPlacement = SettingsToolkit.ReadLocalSetting(WindowPlacementSetting, string.Empty);
        _window = OpenWindow(new WindowSpec
        {
            Title = Resources.AppName,
            Placement = WindowPlacement.TryParse(lastPlacement, out var placement) ? placement : null,
            MinSize = new(520, 560),
            Size = new(612, 740),
            StartupLocation = WindowStartupLocation.CenterScreen,
            SystemBackdrop = SystemBackdrop.Mica,
            FlowDirection = AppLanguages.GetFlowDirection(initialLanguage),
        });
        _window.Language = initialLanguage;

        _window.ActualThemeChanged += (_, _) => SyncBackground();
        _window.Closing += OnClosing;
        SystemLanguageChanged += OnSystemLanguageChanged;
        SyncBackground();

        var store = Services.GetRequiredService<AppStore>();
        _window.SetContent(new AppRoot(store, FolderLauncher.Open));
        _window.Show();

        // The store captures startup failures for the retryable error view.
        _ = store.ReloadAsync();
    }

    private void OnSystemLanguageChanged(object? sender, SystemLanguageChangedEventArgs e)
    {
        if (_explicitLanguage is null)
        {
            _ = AppLanguages.Apply(e.Language, _window);
        }
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        SystemLanguageChanged -= OnSystemLanguageChanged;
        SettingsToolkit.WriteLocalSetting(WindowPlacementSetting, _window.SavePlacement().Serialize());
    }

    private void SyncBackground() => _window.Background = _window.Theme.Colors.SolidBackgroundFillColorBase;
}
