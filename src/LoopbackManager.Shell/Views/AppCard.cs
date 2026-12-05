// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using Sprout;
using Sprout.Controls;
using Sprout.Graphics;
using Sprout.Layout;

using static Sprout.Markup;

namespace LoopbackManager.Shell.Views;

/// <summary>
/// Displays a single AppContainer loopback row with its exemption toggle and working-directory shortcut.
/// </summary>
public sealed partial class AppCard : Control
{
    private readonly Action<string> _openFolder;
    private AppItemStore _item;

    /// <summary>Creates a card bound to <paramref name="item"/>.</summary>
    /// <param name="item">The reactive per-app state.</param>
    /// <param name="openFolder">Callback that opens the app's working directory.</param>
    public AppCard(AppItemStore item, Action<string> openFolder)
    {
        _item = item;
        _openFolder = openFolder;
    }

    /// <summary>
    /// Rebinds a recycled card to <paramref name="item"/> in place so render, interaction, and accessibility nodes
    /// retain their identity while targeting the new row.
    /// </summary>
    /// <param name="item">The replacement row store.</param>
    public void SetItem(AppItemStore item)
    {
        if (ReferenceEquals(_item, item))
        {
            return;
        }

        _item = item;
        RequestBodyReconcile();
    }

    /// <summary>Builds the exemption checkbox and folder shortcut button.</summary>
    public Ui Body => Grid(
        [GridLength.Star(), GridLength.Auto],
        [GridLength.Auto],
        [
            CheckBox(
                Column([
                    Text(_item.DisplayName)
                        .FlowDirection(FlowDirection.DetectFromContent)
                        .Trim(TextTrimming.CharacterEllipsis)
                        .TooltipWhenTrimmed()
                        .HAlign(HorizontalAlignment.Left),
                    Text(_item.PackageFullName)
                        .FlowDirection(FlowDirection.LeftToRight)
                        .FontSize(12f)
                        .Foreground(Brush.Theme(ThemeColorToken.TextFillColorSecondary))
                        .Trim(TextTrimming.CharacterEllipsis)
                        .TooltipWhenTrimmed()
                        .HAlign(HorizontalAlignment.Left),
                ])
                    .Spacing(2f),
                _item.IsLoopback,
                _item.Toggle)
                .ContentSpacing(12f)
                .HorizontalContentAlignment(HorizontalAlignment.Stretch)
                .Automation(new() { Name = _item.DisplayName })
                .VAlign(VerticalAlignment.Center)
                .Cell(0, 0),
            Button(Icon.Fluent(FluentSymbol.Folder, size: 14), OnOpenFolder)
                .Enabled(_item.CanOpenFolder)
                .Automation(new()
                {
                    Name = Resources.OpenWorkDirectory,
                    AutomationId = $"OpenFolderButton_{_item.ContainerName}",
                })
                .ToolTip(Resources.OpenWorkDirectory)
                .VAlign(VerticalAlignment.Center)
                .HAlign(HorizontalAlignment.Right)
                .Cell(1, 0),
        ])
        .Padding(12f, 8f)
        .ColumnSpacing(12f)
        .Background(Brush.Theme(ThemeColorToken.CardBackgroundFillColorDefault))
        .CornerRadius(4f);

    private void OnOpenFolder() => _openFolder(_item.WorkingDirectory);
}
