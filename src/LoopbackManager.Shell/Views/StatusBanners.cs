// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using Sprout;
using Sprout.Controls;
using Sprout.Graphics;
using Sprout.Reactive;

using static Sprout.Markup;

namespace LoopbackManager.Shell.Views;

/// <summary>
/// Displays the dismissible save-failure banner and the partial-load disclosure banner.
/// </summary>
public sealed partial class StatusBanners : Control
{
    private readonly AppStore _store;
    private partial bool IsSaveErrorDismissed { get; set; }

    /// <summary>Creates the status banners bound to <paramref name="store"/>.</summary>
    /// <param name="store">The shared application store.</param>
    public StatusBanners([FixedAtMount] AppStore store) => _store = store;

    private bool ShowSaveError => _store.SaveError is not null && !IsSaveErrorDismissed;

    private string PartialLoadMessage
    {
        get
        {
            var diagnostics = _store.Apps.Value?.Diagnostics;
            if (diagnostics is null)
            {
                // InfoBar fixes title/message widget presence at mount; keep a non-empty closed-state placeholder.
                return Resources.PartialLoadFallbackMessage;
            }

            if (diagnostics.UsedFallback)
            {
                return diagnostics.SkippedCount > 0
                    ? string.Format(Resources.PartialLoadFallbackSkippedMessage, diagnostics.SkippedCount)
                    : Resources.PartialLoadFallbackMessage;
            }

            return string.Format(Resources.PartialLoadSkippedMessage, diagnostics.SkippedCount);
        }
    }

    /// <summary>Builds the stacked inline notification banners.</summary>
    public Ui Body => Column([
        InfoBar(Resources.SaveFailedTitle, Resources.SaveFailedMessage)
            .Severity(InfoBarSeverity.Error)
            .Closable(true)
            .Open(ShowSaveError)
            .OnClosed(_ => IsSaveErrorDismissed = true),
        InfoBar(Resources.PartialLoadTitle, PartialLoadMessage)
            .Severity(InfoBarSeverity.Warning)
            .Closable(false)
            .MessageMaxLines(4)
            .Open(_store.HasPartialLoadWarning),
    ])
        .Spacing(ShowSaveError && _store.HasPartialLoadWarning ? 8f : 0f)
        .Margin(ShowSaveError || _store.HasPartialLoadWarning ? new Thickness(12f, 0f, 12f, 8f) : default);

    /// <inheritdoc/>
    protected override IDisposable? OnMounted()
        => new Effect(() =>
        {
            if (_store.IsSaving)
            {
                IsSaveErrorDismissed = false;
            }
        });
}
