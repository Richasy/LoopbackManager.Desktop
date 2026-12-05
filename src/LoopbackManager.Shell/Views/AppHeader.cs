// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using Sprout;
using Sprout.Controls;
using Sprout.Layout;
using Sprout.Pacing;
using Sprout.Reconcile;

using static Sprout.Markup;

namespace LoopbackManager.Shell.Views;

/// <summary>
/// Search box and save command, with a brief confirmation state after an accepted save succeeds.
/// </summary>
public sealed partial class AppHeader : Control
{
    private readonly AppStore _store;
    private partial bool JustSaved { get; set; }
    private Debouncer? _resetSaved;

    /// <summary>Creates the header bound to <paramref name="store"/>.</summary>
    /// <param name="store">The shared application store.</param>
    public AppHeader([FixedAtMount] AppStore store) => _store = store;

    private string SaveLabel => _store.IsSaving
        ? Resources.Saving
        : JustSaved ? Resources.Saved : Resources.Save;

    /// <summary>Builds the search input and primary save action.</summary>
    public Ui Body => Grid(
        [GridLength.Star(), GridLength.Auto],
        [GridLength.Auto],
        [
            TextBox(_store.Filter, _store.SetFilter)
                .Placeholder(Resources.SearchPlaceholder)
                .Automation(new()
                {
                    Name = Resources.SearchPlaceholder,
                    AutomationId = "AppSearchBox",
                })
                .HAlign(HorizontalAlignment.Stretch)
                .VAlign(VerticalAlignment.Center)
                .Cell(0, 0),
            Button(
                Row([
                    Icon.Fluent(FluentSymbol.Checkmark, size: 14).Visible(JustSaved),
                    AnimatedText(SaveLabel),
                ])
                    .Spacing(6f)
                    .HAlign(HorizontalAlignment.Center)
                    .VAlign(VerticalAlignment.Center),
                OnSave,
                ButtonColorScheme.Accent)
                .Enabled(_store.CanSave && !_store.IsLoading && !_store.IsSaving && !JustSaved)
                .Automation(new()
                {
                    Name = SaveLabel,
                    AutomationId = "SaveButton",
                })
                .VAlign(VerticalAlignment.Stretch)
                .MinWidth(120f)
                .Cell(1, 0),
        ])
        .ColumnSpacing(12f)
        .Padding(12f, 8f);

    /// <inheritdoc/>
    protected override IDisposable? OnMounted()
    {
        _resetSaved = new Debouncer(
            () => JustSaved = false,
            TimeSpan.FromSeconds(1.5));
        return _resetSaved;
    }

    private void OnSave() => _ = SaveAndConfirmAsync();

    private async Task SaveAndConfirmAsync()
    {
        if (await _store.SaveAsync())
        {
            JustSaved = true;
            _resetSaved?.Invoke();
        }
    }
}
