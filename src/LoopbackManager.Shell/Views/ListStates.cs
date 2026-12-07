// Copyright (c) Richasy. All rights reserved.

using Sprout;
using Sprout.Graphics;
using Sprout.Layout;
using Sprout.Reconcile;
using Sprout.Styling;

using static Sprout.Markup;

namespace LoopbackManager.Shell.Views;

/// <summary>
/// Centered indeterminate loading indicator shown while the app inventory is being read.
/// </summary>
[View]
internal readonly partial record struct LoadingStateView()
{
    public Ui Body => Column([
        ProgressRing(new Size(32f, 32f)).HAlign(HorizontalAlignment.Center),
        Text(Resources.Loading)
            .Foreground(Brush.Theme(ThemeColorToken.TextFillColorSecondary))
            .HAlign(HorizontalAlignment.Center),
    ])
        .Spacing(12f)
        .HAlign(HorizontalAlignment.Center)
        .VAlign(VerticalAlignment.Center);
}

/// <summary>
/// Centered empty-state label distinguishing an empty inventory from a search filter with no matches.
/// </summary>
/// <param name="HasFilter">Whether a non-whitespace search filter is active.</param>
[View]
internal readonly partial record struct EmptyStateView(bool HasFilter)
{
    internal string Message => HasFilter ? Resources.NoSearchResults : Resources.NoApps;

    public Ui Body => Text(Message)
        .Automation(new()
        {
            Name = Message,
            AutomationId = "EmptyStateMessage",
        })
        .Foreground(Brush.Theme(ThemeColorToken.TextFillColorSecondary))
        .HAlign(HorizontalAlignment.Center)
        .VAlign(VerticalAlignment.Center);
}

/// <summary>
/// Actionable failure state showing localized recovery guidance, diagnostic details, and a retry link.
/// </summary>
/// <param name="Guidance">Localized recovery instructions.</param>
/// <param name="Details">Formatted diagnostic error details.</param>
/// <param name="OnRetry">Callback invoked when the user retries loading.</param>
[View]
internal readonly partial record struct LoadErrorView(string Guidance, string Details, Action OnRetry)
{
    public Ui Body => Column([
        Text(Resources.LoadFailed)
            .Style(TextStyles.BodyStrong)
            .Align(TextAlignment.Center)
            .HAlign(HorizontalAlignment.Center),
        Text(Guidance)
            .Foreground(Brush.Theme(ThemeColorToken.TextFillColorSecondary))
            .Wrap()
            .Align(TextAlignment.Center)
            .Width(480f)
            .HAlign(HorizontalAlignment.Center),
        Border(
            Flow(
                FlowDirection.LeftToRight,
                Text(Details)
                    .Foreground(Brush.Theme(ThemeColorToken.TextFillColorSecondary))
                    .Style(TextStyles.Caption)
                    .Wrap()
                    .Align(TextAlignment.Leading)))
            .Background(Brush.Theme(ThemeColorToken.CardBackgroundFillColorDefault))
            .BorderBrush(Brush.Theme(ThemeColorToken.CardStrokeColorDefault))
            .BorderThickness(1f)
            .CornerRadius(6f)
            .Padding(12f, 8f)
            .Width(480f)
            .HAlign(HorizontalAlignment.Center),
        HyperlinkButton(Resources.Retry)
            .OnClick(OnRetry)
            .Automation(new()
            {
                Name = Resources.Retry,
                AutomationId = "RetryLoadButton",
            })
            .HAlign(HorizontalAlignment.Center),
    ])
        .Spacing(8f)
        .HAlign(HorizontalAlignment.Center)
        .VAlign(VerticalAlignment.Center);
}
