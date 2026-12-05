// Copyright (c) Richasy. All rights reserved.

using System.ComponentModel;
using LoopbackManager.Shell.Loopback;

namespace LoopbackManager.Shell.Tests;

/// <summary>
/// Verifies <see cref="LoopbackService"/> enumeration orchestration without invoking host FirewallAPI or PackageManager
/// calls: hidden-SID preservation, per-package fallback diagnostics, and cancellation propagation.
/// </summary>
[TestClass]
public sealed class LoopbackServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    // Full-set replacement writes must preserve exempt SIDs without a visible row while excluding visible SIDs
    // regardless of SID string casing.
    [TestMethod]
    public void CreateEnumerationResult_PreservesHiddenExemptSidsCaseInsensitively()
    {
        AppContainerInfo[] apps =
        [
            new("alpha", "Alpha", @"C:\Alpha", "S-1-15-2-VISIBLE-A", "Alpha_1.0.0.0_x64__test", true),
            new("beta", "Beta", @"C:\Beta", "S-1-15-2-visible-b", "Beta_1.0.0.0_x64__test", false),
        ];
        var exempt = new HashSet<string>(
            ["s-1-15-2-visible-a", "S-1-15-2-hidden-b", "S-1-15-2-hidden-a"],
            StringComparer.OrdinalIgnoreCase);

        var result = LoopbackService.CreateEnumerationResult(apps, exempt, AppEnumerationDiagnostics.None);

        string[] expectedPreserved = ["S-1-15-2-hidden-a", "S-1-15-2-hidden-b"];
        Assert.HasCount(2, result.Apps);
        CollectionAssert.AreEqual(expectedPreserved, result.PreservedExemptSids.ToArray());
    }

    // When FirewallAPI batch enumeration fails, LoopbackService must fall back to per-package enumeration with the
    // read exemption set and batch error intact so readable apps and partial-load diagnostics reach callers.
    [TestMethod]
    public async Task GetAppsAsync_WhenBatchEnumerationFails_FallsBackToPackagesWithDiagnosticsAsync()
    {
        var batchFailure = new Win32Exception(1780, "RPC null reference pointer");
        var exemptSids = new HashSet<string>(
            ["S-1-15-2-visible", "S-1-15-2-hidden"],
            StringComparer.OrdinalIgnoreCase);
        var fallbackApp = new AppContainerInfo(
            "FallbackPkg",
            "Fallback App",
            @"C:\FallbackPkg",
            "S-1-15-2-visible",
            "FallbackPkg_1.0.0.0_x64__test",
            true);

        IReadOnlySet<string>? receivedExempt = null;
        Win32Exception? receivedFailure = null;
        var service = new LoopbackService(
            () => exemptSids,
            (_, _) => (null, batchFailure),
            (exempt, failure, _) =>
            {
                receivedExempt = exempt;
                receivedFailure = failure;
                return LoopbackService.CreateEnumerationResult(
                    [fallbackApp],
                    exempt,
                    new AppEnumerationDiagnostics(true, 1, $"{failure.GetType().Name}: {failure.Message}"));
            },
            _ => throw new InvalidOperationException("Enumeration must not mutate exemptions."));

        var result = await service.GetAppsAsync(TestContext.CancellationToken);

        Assert.AreSame(batchFailure, receivedFailure);
        Assert.AreSame(exemptSids, receivedExempt);
        Assert.AreEqual("Fallback App", result.Apps.Single().DisplayName);
        Assert.IsTrue(result.Apps.Single().IsExempt);
        Assert.AreEqual("S-1-15-2-hidden", result.PreservedExemptSids.Single());
        Assert.IsTrue(result.Diagnostics.UsedFallback);
        Assert.IsTrue(result.Diagnostics.IsPartial);
        Assert.AreEqual(1, result.Diagnostics.SkippedCount);
        Assert.Contains("RPC null reference pointer", result.Diagnostics.BatchFailureDetails ?? string.Empty);
    }

    // Superseded reloads and store disposal cancel enumeration; cancellation before or during batch enumeration must
    // propagate OperationCanceledException rather than falling back or being swallowed.
    [TestMethod]
    public async Task GetAppsAsync_WhenCanceledBeforeOrDuringEnumeration_PropagatesCancellationWithoutFallbackAsync()
    {
        var exemptCalls = 0;
        var batchCalls = 0;
        var fallbackCalls = 0;

        using var preCanceled = new CancellationTokenSource();
        preCanceled.Cancel();

        var preCancelService = new LoopbackService(
            () =>
            {
                exemptCalls++;
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            },
            (_, _) =>
            {
                batchCalls++;
                return (new AppEnumerationResult([]), null);
            },
            (_, _, _) =>
            {
                fallbackCalls++;
                return new AppEnumerationResult([]);
            },
            _ => throw new InvalidOperationException("Enumeration must not mutate exemptions."));

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => preCancelService.GetAppsAsync(preCanceled.Token));
        Assert.AreEqual(0, exemptCalls);
        Assert.AreEqual(0, batchCalls);
        Assert.AreEqual(0, fallbackCalls);

        using var midEnumeration = new CancellationTokenSource();
        var midCancelService = new LoopbackService(
            () =>
            {
                exemptCalls++;
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            },
            (_, ct) =>
            {
                batchCalls++;
                midEnumeration.Cancel();
                ct.ThrowIfCancellationRequested();
                return (null, new Win32Exception(1780));
            },
            (_, _, _) =>
            {
                fallbackCalls++;
                return new AppEnumerationResult([]);
            },
            _ => throw new InvalidOperationException("Enumeration must not mutate exemptions."));

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => midCancelService.GetAppsAsync(midEnumeration.Token));
        Assert.AreEqual(1, exemptCalls);
        Assert.AreEqual(1, batchCalls);
        Assert.AreEqual(0, fallbackCalls);
    }
}
