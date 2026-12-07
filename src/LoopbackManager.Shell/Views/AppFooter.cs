// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using Sprout;
using Sprout.Graphics;
using Sprout.Layout;

using static Sprout.Markup;

namespace LoopbackManager.Shell.Views;

/// <summary>
/// Bulk selection, reset, and refresh commands pinned to the bottom of the window.
/// </summary>
public sealed partial class AppFooter : Control
{
    private readonly AppStore _store;

    /// <summary>Creates the footer bound to <paramref name="store"/>.</summary>
    /// <param name="store">The shared application store.</param>
    public AppFooter([FixedAtMount] AppStore store) => _store = store;

    /// <summary>Builds the footer command strip.</summary>
    public Ui Body => Grid(
        [GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Star(), GridLength.Auto],
        [GridLength.Auto],
        [
            HyperlinkButton(Resources.SelectAll)
                .OnClick(_store.SelectAll)
                .Automation(new()
                {
                    Name = Resources.SelectAll,
                    AutomationId = "SelectAllButton",
                })
                .Enabled(_store.CanSelectAll && !_store.IsLoading)
                .Cell(0, 0),
            Divider.Vertical().Cell(1, 0),
            HyperlinkButton(Resources.Reset)
                .OnClick(_store.ResetAll)
                .Automation(new()
                {
                    Name = Resources.Reset,
                    AutomationId = "ResetButton",
                })
                .Enabled(_store.CanSave && !_store.IsLoading)
                .Cell(2, 0),
            HyperlinkButton(Resources.Refresh)
                .OnClick(OnRefresh)
                .Automation(new()
                {
                    Name = Resources.Refresh,
                    AutomationId = "RefreshButton",
                })
                .Enabled(!_store.IsLoading && !_store.IsSaving)
                .Cell(4, 0),
        ])
        .ColumnSpacing(12f)
        .Padding(12f, 8f)
        .Background(Brush.Theme(ThemeColorToken.CardBackgroundFillColorDefault))
        .BorderBrush(Brush.Theme(ThemeColorToken.CardStrokeColorDefault))
        .BorderThickness(0f, 1f, 0f, 0f);

    private void OnRefresh() => _ = _store.ReloadAsync();
}
