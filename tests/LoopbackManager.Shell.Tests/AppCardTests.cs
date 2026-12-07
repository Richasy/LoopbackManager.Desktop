// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell.State;
using LoopbackManager.Shell.Views;
using Sprout.Semantics;

namespace LoopbackManager.Shell.Tests;

/// <summary>
/// Verifies virtualized <see cref="AppCard"/> row recycling: accessible state, toggle callbacks, and open-folder
/// targeting must follow the replacement row while retaining the same render, interaction, and semantics nodes.
/// </summary>
[TestClass]
public sealed class AppCardTests
{
    private static readonly string[] _expectedOriginal = [@"C:\Original"];
    private static readonly string[] _expectedBoth = [@"C:\Original", @"C:\Refreshed"];

    // Recycled rows must rebind checkbox and folder-button actions to the replacement AppItemStore without replacing
    // the underlying tree nodes or reacting to subsequent edits on the retired row.
    [TestMethod]
    public void Rebind_UpdatesAccessibleStateAndActions_WithoutReplacingTheRow()
    {
        var openedPaths = new List<string>();
        using var original = CreateItem("Original", @"C:\Original");
        using var replacement = CreateItem("Refreshed", @"C:\Refreshed");
        using var card = new AppCard(original, openedPaths.Add);
        card.Mount();
        var render = card.Render;
        var interaction = card.Interaction;
        var toggle = FindToggle(card.Semantics!);
        var openFolder = FindButton(card.Semantics!, "OpenFolderButton_container");
        Assert.IsNotNull(toggle);
        Assert.IsNotNull(openFolder);

        toggle.Toggled!();
        openFolder.Invoked!();
        Assert.IsTrue(original.IsLoopback);
        Assert.IsTrue(toggle.IsChecked);
        CollectionAssert.AreEqual(_expectedOriginal, openedPaths);

        card.SetItem(replacement);

        Assert.AreSame(render, card.Render);
        Assert.AreSame(interaction, card.Interaction);
        Assert.AreSame(toggle, FindToggle(card.Semantics!));
        Assert.AreEqual("Refreshed", toggle.Name);
        Assert.IsFalse(toggle.IsChecked);

        toggle.Toggled!();
        openFolder.Invoked!();
        Assert.IsTrue(replacement.IsLoopback, "the retained accessible action must target the refreshed store.");
        Assert.IsTrue(original.IsLoopback, "the old store must no longer receive row actions.");
        CollectionAssert.AreEqual(_expectedBoth, openedPaths);

        original.Set(false);
        Assert.IsTrue(toggle.IsChecked, "changes to the old store must not redraw the recycled row.");
    }

    private static AppItemStore CreateItem(string name, string workingDirectory)
        => new(new("container", name, workingDirectory, "S-1-15-2-1", "TestPackage", false));

    private static SemanticsNode? FindToggle(SemanticsNode root)
        => root.Toggled is not null ? root : root.Children.Select(FindToggle).FirstOrDefault(node => node is not null);

    private static SemanticsNode? FindButton(SemanticsNode root, string automationId)
        => root.AutomationId == automationId
            ? root
            : root.Children.Select(child => FindButton(child, automationId)).FirstOrDefault(node => node is not null);
}
