// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using Sprout;
using Sprout.Controls;
using Sprout.Graphics;
using Sprout.Widgets;

using static Sprout.Markup;

namespace LoopbackManager.Shell.Views;

/// <summary>
/// Virtualizes app rows and overlays loading, failure, or empty states. Keeps the scroller mounted across all load
/// phases so its native wheel-input host is established before the initial load completes.
/// </summary>
public sealed partial class AppList : Control
{
    private readonly AppStore _store;
    private readonly Func<AppItemStore, AppCard> _createCard;

    /// <summary>Creates the app list bound to <paramref name="store"/>.</summary>
    /// <param name="store">The shared application store.</param>
    /// <param name="openFolder">Callback that opens an app's working directory.</param>
    public AppList([FixedAtMount] AppStore store, [FixedAtMount] Action<string> openFolder)
    {
        _store = store;
        _createCard = item => new AppCard(item, openFolder);
    }

    private bool ShowEmpty => _store.Apps.IsSuccess && _store.FilteredApps.Count == 0;

    private bool ShowLoading => _store.Apps.IsIdle || _store.Apps.IsLoading;

    private bool HasFilter => !string.IsNullOrWhiteSpace(_store.Filter);

    private string LoadErrorGuidance => _store.LoadError?.Guidance ?? string.Empty;

    private string LoadErrorDetails => _store.LoadError is { } error
        ? $"{Resources.LoadErrorDetails}: {error.Details}"
        : string.Empty;

    /// <summary>Builds the permanently mounted scroll host and its conditional phase overlays.</summary>
    public Ui Body => Overlay([
        ScrollView(
            ItemsRepeater(
                _store.FilteredApps,
                static item => item.Sid,
                _createCard,
                static (card, item) => card.SetItem(item),
                new UniformGridLayout
                {
                    ItemWidth = 320f,
                    ItemHeight = 56f,
                    ColumnSpacing = 8f,
                    RowSpacing = 8f,
                    ItemsStretch = UniformGridItemsStretch.Fill,
                })
                .KeyboardNavigation()
                .Margin(new Thickness(0f, 0f, 0f, 8f)))
            .Vertical(ScrollMode.Auto)
            .HorizontalScrollBar(ScrollBarVisibility.Hidden)
            .Padding(12f, 0f)
            .Automation(new() { AutomationId = "AppListScrollView" }),
        When(ShowLoading, new LoadingStateView()),
        When(_store.Apps.IsError, new LoadErrorView(LoadErrorGuidance, LoadErrorDetails, OnRetry)),
        When(ShowEmpty, new EmptyStateView(HasFilter)),
    ]);

    private void OnRetry() => _ = _store.ReloadAsync();
}
