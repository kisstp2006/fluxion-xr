// SPDX-License-Identifier: MIT OR Apache-2.0
// Runs the OpenXR binding's tests without a headset. Arguments are filters: a test runs when its "group/name" holds one of them, or
// every test when there are none. "--layout <file>" names the file the layout test reads.
using System.Diagnostics;

namespace Fluxion.Xr.Tests;

internal static class Program
{
    private static readonly (string Group, string Name, Action Run)[] Tests =
    [
        ("Runtime", "ManifestNamesTheLibrary", RuntimeTest.ManifestNamesTheLibrary),
        ("Runtime", "ManifestRefusals", RuntimeTest.ManifestRefusals),
        ("Runtime", "EnvironmentWins", RuntimeTest.EnvironmentWins),
        ("Runtime", "AMissingLibraryIsAReason", RuntimeTest.AMissingLibraryIsAReason),
        ("Runtime", "NegotiationAcceptsVersionOne", RuntimeTest.NegotiationAcceptsVersionOne),
        ("Runtime", "NegotiationRefusals", RuntimeTest.NegotiationRefusals),
        ("Runtime", "TheInstalledRuntimeNegotiates", RuntimeTest.TheInstalledRuntimeNegotiates),
        ("Instance", "AnInstanceTakesTheExtensionsOffered", InstanceTest.AnInstanceTakesTheExtensionsOffered),
        ("Instance", "TheSystemDescribesTheHeadset", InstanceTest.TheSystemDescribesTheHeadset),
        ("Instance", "NoHeadsetIsAnAnswer", InstanceTest.NoHeadsetIsAnAnswer),
        ("Instance", "RequirementsNameTheCard", InstanceTest.RequirementsNameTheCard),
        ("Instance", "VulkanGoesThroughTheRuntime", InstanceTest.VulkanGoesThroughTheRuntime),
        ("Instance", "VulkanPicksTheDeviceOfTheAdapter", InstanceTest.VulkanPicksTheDeviceOfTheAdapter),
        ("Instance", "VulkanGoesThroughTheInstalledLoader", InstanceTest.VulkanGoesThroughTheInstalledLoader),
        ("Instance", "PathsAreChecked", InstanceTest.PathsAreChecked),
        ("Instance", "EnumerationRetriesWhenTheCountGrows", InstanceTest.EnumerationRetriesWhenTheCountGrows),
        ("Instance", "EventsComeInOrder", InstanceTest.EventsComeInOrder),
        ("Instance", "AnInstanceThatCannotLoadItsFunctionsIsDestroyed", InstanceTest.AnInstanceThatCannotLoadItsFunctionsIsDestroyed),
        ("Instance", "AnInstanceDisposesOnceAndRefusesLaterUse", InstanceTest.AnInstanceDisposesOnceAndRefusesLaterUse),
        ("Instance", "AnEntryOfAGoneRuntimeAnswersAnError", InstanceTest.AnEntryOfAGoneRuntimeAnswersAnError),
        ("Instance", "AHandleOfAnEarlierRuntimeNamesNothingInTheNext", InstanceTest.AHandleOfAnEarlierRuntimeNamesNothingInTheNext),
        ("Session", "ASessionGoesFromIdleToFocused", SessionTest.ASessionGoesFromIdleToFocused),
        ("Session", "ASessionStopsAndExits", SessionTest.ASessionStopsAndExits),
        ("Session", "TheRuntimeMovesTheStates", SessionTest.TheRuntimeMovesTheStates),
        ("Session", "BeginBeforeReadyThrows", SessionTest.BeginBeforeReadyThrows),
        ("Session", "ABindingNeedsItsExtension", SessionTest.ABindingNeedsItsExtension),
        ("Session", "ASessionNeedsAWorkingBinding", SessionTest.ASessionNeedsAWorkingBinding),
        ("Session", "TheRequirementsAreAskedFirst", SessionTest.TheRequirementsAreAskedFirst),
        ("Session", "EveryApiMakesASession", SessionTest.EveryApiMakesASession),
        ("Session", "RefreshRatesFromTheRuntime", SessionTest.RefreshRatesFromTheRuntime),
        ("Session", "WithoutTheExtensionThereAreNoRefreshRates", SessionTest.WithoutTheExtensionThereAreNoRefreshRates),
        ("Session", "ALostSessionNeverThrowsOnDisposal", SessionTest.ALostSessionNeverThrowsOnDisposal),
        ("Session", "ASessionLostBeforeItIsPolledIsLostAtItsFirstFailedCall", SessionTest.ASessionLostBeforeItIsPolledIsLostAtItsFirstFailedCall),
        ("Session", "DisposingTheInstanceTakesItsChildren", SessionTest.DisposingTheInstanceTakesItsChildren),
        ("Session", "ASecondSessionOnOneInstanceIsRefused", SessionTest.ASecondSessionOnOneInstanceIsRefused),
        ("Session", "ALostSessionIsFoundByItsRefreshRate", SessionTest.ALostSessionIsFoundByItsRefreshRate),
        ("Session", "ASessionThatFailsToDestroyDoesNotStopTheInstance", SessionTest.ASessionThatFailsToDestroyDoesNotStopTheInstance),
        ("Session", "ADisposedSessionLeavesItsInstance", SessionTest.ADisposedSessionLeavesItsInstance),
        ("Session", "AnInstanceLossIsAnEvent", SessionTest.AnInstanceLossIsAnEvent),
        ("Frame", "AFrameGoesRound", FrameTest.AFrameGoesRound),
        ("Frame", "TheClockMovesByTheDisplayPeriod", FrameTest.TheClockMovesByTheDisplayPeriod),
        ("Frame", "AFrameIsBegunBeforeTheNextOneIsWaitedFor", FrameTest.AFrameIsBegunBeforeTheNextOneIsWaitedFor),
        ("Frame", "AFrameThatShouldNotRenderStillEnds", FrameTest.AFrameThatShouldNotRenderStillEnds),
        ("Frame", "AGenerousViewSpanIsClamped", FrameTest.AGenerousViewSpanIsClamped),
        ("Frame", "ARefusedLayerLeavesNoOwnerBehind", FrameTest.ARefusedLayerLeavesNoOwnerBehind),
        ("Frame", "ViewsSitApartByTheEyeDistance", FrameTest.ViewsSitApartByTheEyeDistance),
        ("Frame", "DepthReachesTheLayer", FrameTest.DepthReachesTheLayer),
        ("Frame", "DepthNeedsItsExtension", FrameTest.DepthNeedsItsExtension),
        ("Frame", "AQuadKeepsItsPlace", FrameTest.AQuadKeepsItsPlace),
        ("Frame", "TheOrderIsKept", FrameTest.TheOrderIsKept),
        ("Frame", "TheRuntimeRefusesWhatTheLibraryAllows", FrameTest.TheRuntimeRefusesWhatTheLibraryAllows),
        ("Frame", "ALayerNeverNamesADeadObject", FrameTest.ALayerNeverNamesADeadObject),
        ("Frame", "ASteadyFrameAllocatesNothing", FrameTest.ASteadyFrameAllocatesNothing),
        ("Frame", "ALostSessionNeverThrowsInAFrame", FrameTest.ALostSessionNeverThrowsInAFrame),
        ("Frame", "ALossTheSessionWasToldOfIsNoDifferent", FrameTest.ALossTheSessionWasToldOfIsNoDifferent),
        ("Frame", "AnInstanceLossNeverThrowsInAFrame", FrameTest.AnInstanceLossNeverThrowsInAFrame),
        ("Frame", "AnInstanceLossIsFoundByPolling", FrameTest.AnInstanceLossIsFoundByPolling),
        ("Frame", "EveryApiHasItsFormatsAndImages", FrameTest.EveryApiHasItsFormatsAndImages),
        ("Frame", "SpacesKnowTheirPlaces", FrameTest.SpacesKnowTheirPlaces),
        ("Frame", "ABareHeadsetHasNoStageBounds", FrameTest.ABareHeadsetHasNoStageBounds),
        ("Frame", "DisposingTakesTheChildrenFirst", FrameTest.DisposingTakesTheChildrenFirst),
        ("Action", "ATriggerReadsItsValue", ActionTest.ATriggerReadsItsValue),
        ("Action", "ButtonsChangeSinceLastSync", ActionTest.ButtonsChangeSinceLastSync),
        ("Action", "SubactionPathsSplitTheHands", ActionTest.SubactionPathsSplitTheHands),
        ("Action", "AThumbstickReadsBothAxes", ActionTest.AThumbstickReadsBothAxes),
        ("Action", "UnboundActionsAreInactive", ActionTest.UnboundActionsAreInactive),
        ("Action", "AGripPoseFollowsTheHand", ActionTest.AGripPoseFollowsTheHand),
        ("Action", "HapticsReachTheHand", ActionTest.HapticsReachTheHand),
        ("Action", "TheProfileIsReportedAfterAttach", ActionTest.TheProfileIsReportedAfterAttach),
        ("Action", "NoProfileBeforeAttachIsTheRuntimesAnswer", ActionTest.NoProfileBeforeAttachIsTheRuntimesAnswer),
        ("Action", "BindingsOfOtherProfilesAreIgnored", ActionTest.BindingsOfOtherProfilesAreIgnored),
        ("Action", "OnlyKnownProfilesAreSuggestedFor", ActionTest.OnlyKnownProfilesAreSuggestedFor),
        ("Action", "AnAttachedSetStaysFixedWhenItsSessionIsGone", ActionTest.AnAttachedSetStaysFixedWhenItsSessionIsGone),
        ("Action", "SyncingWithoutFocusReadsInactive", ActionTest.SyncingWithoutFocusReadsInactive),
        ("Action", "BindingsAreFixedByAttaching", ActionTest.BindingsAreFixedByAttaching),
        ("Action", "NamesAreChecked", ActionTest.NamesAreChecked),
        ("Action", "DisposingTakesTheActionsFirst", ActionTest.DisposingTakesTheActionsFirst),
        ("Action", "ASteadyFrameWithActionsAllocatesNothing", ActionTest.ASteadyFrameWithActionsAllocatesNothing),
        ("Hand", "AHandsVelocityIsReadWithItsPlace", HandTest.AHandsVelocityIsReadWithItsPlace),
        ("Hand", "ABareHandsJointsAreFound", HandTest.ABareHandsJointsAreFound),
        ("Hand", "HandsAreTrackedOnlyWhereAllowed", HandTest.HandsAreTrackedOnlyWhereAllowed),
        ("Mask", "TheSimulatedRuntimeOffersAMask", MaskTest.TheSimulatedRuntimeOffersAMask),
        ("Mask", "TheMaskIsReadInTwoCalls", MaskTest.TheMaskIsReadInTwoCalls),
        ("Mask", "AChangedMaskIsAnEvent", MaskTest.AChangedMaskIsAnEvent),
        ("Mask", "WithoutTheExtensionThereIsNoMask", MaskTest.WithoutTheExtensionThereIsNoMask),
        ("Mask", "ALostSessionAnswersForItsMask", MaskTest.ALostSessionAnswersForItsMask),
        ("Mask", "ASteadyFrameReadingAChangedMaskAllocatesNothing", MaskTest.ASteadyFrameReadingAChangedMaskAllocatesNothing),
        ("RealRuntime", "TheInstalledRuntimeMakesAnInstance", RealRuntimeTest.TheInstalledRuntimeMakesAnInstance),
        ("Layout", "EveryItemMatches", LayoutTest.EveryItemMatches),
    ];

    private static int Main(string[] arguments)
    {
        var filters = new List<string>();
        for (var index = 0; index < arguments.Length; index++)
        {
            if (arguments[index] == "--layout" && index + 1 < arguments.Length)
                Test.LayoutFile = arguments[++index];
            else
                filters.Add(arguments[index]);
        }

        var ran = 0;
        var failedTests = 0;
        var clock = Stopwatch.StartNew();
        foreach (var (group, name, run) in Tests)
        {
            var fullName = $"{group}/{name}";
            if (filters.Count != 0 && !filters.Any(filter => fullName.Contains(filter, StringComparison.OrdinalIgnoreCase)))
                continue;
            ran++;
            var failuresBefore = Test.Failures;
            try
            {
                run();
            }
            catch (SkipException skip)
            {
                Test.CountSkip();
                Console.WriteLine($"SKIP {fullName}: {skip.Message}");
            }
            catch (Exception exception)
            {
                Test.Fail($"{fullName} threw {exception}");
            }
            if (Test.Failures != failuresBefore)
            {
                failedTests++;
                Console.WriteLine($"FAIL {fullName}");
            }
        }
        Console.WriteLine($"{ran - failedTests} of {ran} tests passed, {Test.Checks} checks, {Test.Failures} failed, {Test.Skips} skipped, in {clock.Elapsed.TotalSeconds:F2} s");
        return failedTests == 0 && ran != 0 ? 0 : 1;
    }
}
