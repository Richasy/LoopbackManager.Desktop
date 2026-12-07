// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using LoopbackManager.Shell.Views;

using Sprout;
using Sprout.Layout;

using static Sprout.Markup;

namespace LoopbackManager.Shell;

/// <summary>
/// Composes the header, status banners, permanently mounted app list, and footer over the shared store.
/// </summary>
public sealed partial class AppRoot : Control
{
    private readonly AppStore _store;
    private readonly Action<string> _openFolder;

    /// <summary>Creates the root layout bound to <paramref name="store"/>.</summary>
    /// <param name="store">The shared application store.</param>
    /// <param name="openFolder">Callback that opens an app's working directory.</param>
    public AppRoot([FixedAtMount] AppStore store, [FixedAtMount] Action<string> openFolder)
    {
        _store = store;
        _openFolder = openFolder;
    }

    /// <summary>Builds the top-level window grid.</summary>
    public Ui Body => Grid(
        [GridLength.Star()],
        [GridLength.Auto, GridLength.Auto, GridLength.Star(), GridLength.Auto],
        [
            AppHeader(_store).Cell(0, 0),
            StatusBanners(_store).Cell(0, 1),
            AppList(_store, _openFolder).Cell(0, 2),
            AppFooter(_store).Cell(0, 3),
        ]);
}
