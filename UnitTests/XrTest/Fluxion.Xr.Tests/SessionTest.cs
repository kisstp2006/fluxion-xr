// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;
using Fluxion.Xr.Simulation;

namespace Fluxion.Xr.Tests;

/// <summary>Sessions on each graphics API, their states, the refresh rate and their disposal, against the simulated runtime.</summary>
internal static unsafe class SessionTest
{
    private const nint FakeDevice = 0x1000;
    private const nint FakeQueue = 0x2000;
    private const nint FakeVulkanInstance = 0x3000;
    private const nint FakeVulkanPhysicalDevice = 0x4000;
    private const uint QueueFamily = 1;
    private const uint QueueIndex = 2;
    private const float FasterRate = 90f;
    private const float UnsupportedRate = 61f;

    private static readonly SimulatedHeadset Headset = SimulatedHeadset.Default with { RefreshRates = [72f, 90f] };

    public static void ASessionGoesFromIdleToFocused()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = Session(instance);
        Test.Bool(session.State == SessionState.Unknown);
        Test.Bool(!session.IsRunning && !session.IsLost);

        ExpectState(instance, session, SessionState.Idle);
        ExpectState(instance, session, SessionState.Ready);
        session.Begin();
        Test.Bool(session.IsRunning);
        ExpectState(instance, session, SessionState.Synchronized);
        ExpectState(instance, session, SessionState.Visible);
        ExpectState(instance, session, SessionState.Focused);
        Test.Bool(!instance.PollEvent(out _));
        Test.Bool(session.IsRunning);
    }

    public static void ASessionStopsAndExits()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = RunningSession(instance);

        session.RequestExit();
        ExpectState(instance, session, SessionState.Stopping);
        session.End();
        Test.Bool(!session.IsRunning);
        ExpectState(instance, session, SessionState.Idle);
        ExpectState(instance, session, SessionState.Exiting);
        Test.Bool(!instance.PollEvent(out _));
    }

    public static void TheRuntimeMovesTheStates()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = RunningSession(instance);

        simulated.Unfocus();
        ExpectState(instance, session, SessionState.Visible);
        simulated.Focus();
        ExpectState(instance, session, SessionState.Focused);
        simulated.Hide();
        ExpectState(instance, session, SessionState.Synchronized);
        simulated.Show();
        ExpectState(instance, session, SessionState.Visible);

        // The runtime stops the session by itself, and the application may begin it again after it is ready once more.
        simulated.Stop();
        ExpectState(instance, session, SessionState.Stopping);
        var tooEarly = Catch<XrException>(() => session.Begin());
        Test.Bool(tooEarly?.Result == XrResult.ErrorSessionRunning);
        session.End();
        ExpectState(instance, session, SessionState.Idle);
        Test.Bool(!instance.PollEvent(out _));
        var notReady = Catch<XrException>(() => session.Begin());
        Test.Bool(notReady?.Result == XrResult.ErrorSessionNotReady);
    }

    public static void BeginBeforeReadyThrows()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = Session(instance);

        var early = Catch<XrException>(() => session.Begin());
        Test.Bool(early?.Result == XrResult.ErrorSessionNotReady);
        Test.Contains(early?.Message, "xrBeginSession");
        Test.Bool(!session.IsRunning);

        var notRunning = Catch<XrException>(() => session.End());
        Test.Bool(notRunning?.Result == XrResult.ErrorSessionNotRunning);
        var noExit = Catch<XrException>(() => session.RequestExit());
        Test.Bool(noExit?.Result == XrResult.ErrorSessionNotRunning);

        // Ending a session the runtime has not asked to stop is refused as well.
        ExpectState(instance, session, SessionState.Idle);
        ExpectState(instance, session, SessionState.Ready);
        session.Begin();
        var notStopping = Catch<XrException>(() => session.End());
        Test.Bool(notStopping?.Result == XrResult.ErrorSessionNotStopping);
        Test.Bool(session.IsRunning);
    }

    public static void ABindingNeedsItsExtension()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var system = System(instance);
        var refused = Catch<InvalidOperationException>(() => system.CreateSession(GraphicsBinding.Vulkan(FakeVulkanInstance, FakeVulkanPhysicalDevice, FakeDevice, QueueFamily, QueueIndex)));
        Test.Bool(refused != null);
        Test.Contains(refused?.Message, XrExtensions.Vulkan2);
        var d3d12 = Catch<InvalidOperationException>(() => system.CreateSession(GraphicsBinding.D3D12(FakeDevice, FakeQueue)));
        Test.Contains(d3d12?.Message, XrExtensions.D3D12);

        // Whatever the library does not catch, the simulated runtime refuses by itself: the binding of an API that is not enabled.
        var binding = new GraphicsBindingD3D12KHR { Type = StructureType.GraphicsBindingD3D12KHR, Device = (void*)FakeDevice, Queue = (void*)FakeQueue };
        Test.Bool(RawCreate(instance, system, &binding, out _) == XrResult.ErrorGraphicsDeviceInvalid);
    }

    public static void ASessionNeedsAWorkingBinding()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var system = System(instance);
        system.D3D11Requirements();

        Test.Bool(RawCreate(instance, system, null, out _) == XrResult.ErrorGraphicsDeviceInvalid);
        var noDevice = new GraphicsBindingD3D11KHR { Type = StructureType.GraphicsBindingD3D11KHR };
        Test.Bool(RawCreate(instance, system, &noDevice, out _) == XrResult.ErrorGraphicsDeviceInvalid);
        var wrongSystem = new GraphicsBindingD3D11KHR { Type = StructureType.GraphicsBindingD3D11KHR, Device = (void*)FakeDevice };
        var info = new SessionCreateInfo { Type = StructureType.SessionCreateInfo, Next = &wrongSystem, SystemId = system.Id + 1 };
        ulong handle;
        Test.Bool(instance.Functions.CreateSession(instance.Handle, &info, &handle) == XrResult.ErrorSystemInvalid);
        Test.Int(simulated.LiveSessionCount, 0);
    }

    public static void TheRequirementsAreAskedFirst()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var system = System(instance);

        var binding = new GraphicsBindingD3D11KHR { Type = StructureType.GraphicsBindingD3D11KHR, Device = (void*)FakeDevice };
        Test.Bool(RawCreate(instance, system, &binding, out _) == XrResult.ErrorGraphicsRequirementsCallMissing);
        Test.Int(simulated.LiveSessionCount, 0);

        // The library asks by itself.
        using var session = system.CreateSession(GraphicsBinding.D3D11(FakeDevice));
        Test.Int(simulated.LiveSessionCount, 1);
        Test.Bool(session.System == system);
        Test.Bool(session.Binding.Api == GraphicsApi.D3D11);

        // Having asked, the program's own call is not needed again and the raw call passes once the first session makes room.
        Test.Bool(RawCreate(instance, system, &binding, out _) == XrResult.ErrorLimitReached);
        session.Dispose();
        Test.Bool(RawCreate(instance, system, &binding, out var rawHandle) == XrResult.Success);
        instance.Functions.DestroySession(rawHandle);
    }

    public static void EveryApiMakesASession()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D11, XrExtensions.D3D12, XrExtensions.Vulkan2] });
        var system = System(instance);

        var bindings = new[]
        {
            GraphicsBinding.D3D11(FakeDevice),
            GraphicsBinding.D3D12(FakeDevice, FakeQueue),
            GraphicsBinding.Vulkan(FakeVulkanInstance, FakeVulkanPhysicalDevice, FakeDevice, QueueFamily, QueueIndex),
        };
        foreach (var binding in bindings)
        {
            using var session = system.CreateSession(binding);
            Test.Bool(session.Binding.Api == binding.Api);
            Test.Bool(session.Binding.Device == FakeDevice);
            ExpectState(instance, session, SessionState.Idle);
            ExpectState(instance, session, SessionState.Ready);
        }
        Test.Int(simulated.LiveSessionCount, 0);

        var vulkan = GraphicsBinding.Vulkan(FakeVulkanInstance, FakeVulkanPhysicalDevice, FakeDevice, QueueFamily, QueueIndex);
        Test.Bool(vulkan.Instance == FakeVulkanInstance && vulkan.PhysicalDevice == FakeVulkanPhysicalDevice);
        Test.Int(vulkan.QueueFamily, QueueFamily);
        Test.Int(vulkan.QueueIndex, QueueIndex);
        Test.Bool(GraphicsBinding.D3D12(FakeDevice, FakeQueue).Queue == FakeQueue);
    }

    public static void RefreshRatesFromTheRuntime()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        using var session = Session(instance);
        Test.Bool(session.RefreshRates.SequenceEqual(Headset.RefreshRates));
        Test.Bool(session.RefreshRate == Headset.RefreshRates[0]);
        ExpectState(instance, session, SessionState.Idle);
        ExpectState(instance, session, SessionState.Ready);

        session.RequestRefreshRate(FasterRate);
        Test.Bool(instance.PollEvent(out var changed));
        Test.Bool(changed.Kind == XrEventKind.RefreshRateChanged);
        Test.Bool(changed.FromRate == Headset.RefreshRates[0]);
        Test.Bool(changed.ToRate == FasterRate);
        Test.Bool(session.RefreshRate == FasterRate);
        Test.Bool(!instance.PollEvent(out _));

        // The same rate again changes nothing and says nothing.
        session.RequestRefreshRate(FasterRate);
        Test.Bool(!instance.PollEvent(out _));

        var refused = Catch<XrException>(() => session.RequestRefreshRate(UnsupportedRate));
        Test.Bool(refused?.Result == XrResult.ErrorDisplayRefreshRateUnsupportedFB);
        Test.Bool(session.RefreshRate == FasterRate);
    }

    public static void WithoutTheExtensionThereAreNoRefreshRates()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D11] });
        using var session = Session(instance);
        Test.Int(session.RefreshRates.Length, 0);
        Test.Bool(session.RefreshRate == 0f);
        var refused = Catch<InvalidOperationException>(() => session.RequestRefreshRate(FasterRate));
        Test.Contains(refused?.Message, XrExtensions.RefreshRate);
    }

    public static void ALostSessionNeverThrowsOnDisposal()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = RunningSession(instance);

        simulated.Lose();
        ExpectState(instance, session, SessionState.LossPending);
        Test.Bool(session.IsLost);

        Test.Bool(Catch<XrException>(() => session.End())?.Result == XrResult.ErrorSessionLost);
        Test.Bool(Catch<XrException>(() => session.RequestExit())?.Result == XrResult.ErrorSessionLost);
        Test.Bool(Catch<XrException>(() => session.Begin())?.Result == XrResult.ErrorSessionLost);
        Test.Bool(Catch<XrException>(() => session.RequestRefreshRate(FasterRate))?.Result == XrResult.ErrorSessionLost);

        session.Dispose();
        session.Dispose();
        Test.Int(simulated.LiveSessionCount, 0);
        Test.Bool(Catch<ObjectDisposedException>(() => session.Begin()) != null);
    }

    public static void ASessionLostBeforeItIsPolledIsLostAtItsFirstFailedCall()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = Session(instance);
        simulated.Lose();
        Test.Bool(!session.IsLost);
        Test.Bool(Catch<XrException>(() => session.Begin())?.Result == XrResult.ErrorSessionLost);
        Test.Bool(session.IsLost);
    }

    public static void DisposingTheInstanceTakesItsChildren()
    {
        using var simulated = new SimulatedRuntime(Headset);
        var instance = Instance(simulated);
        var session = Session(instance);
        var set = instance.CreateActionSet("gameplay", "Gameplay");
        Test.Int(simulated.LiveSessionCount, 1);

        instance.Dispose();
        Test.Int(simulated.LiveSessionCount, 0);
        Test.Int(simulated.LiveInstanceCount, 0);
        Test.Bool(simulated.Destroyed.SequenceEqual(["xrDestroyActionSet", "xrDestroySession", "xrDestroyInstance"]));

        instance.Dispose();
        Test.Int(simulated.Destroyed.Count, 3);
        Test.Bool(Catch<ObjectDisposedException>(() => session.Begin()) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => _ = session.RefreshRate) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => set.CreateAction("trigger", "Trigger", ActionType.FloatInput)) != null);
        session.Dispose();
        Test.Int(simulated.Destroyed.Count, 3);

        // Two instances each take their own session with them.
        var first = Instance(simulated);
        var second = Instance(simulated);
        var firstSession = Session(first);
        var secondSession = Session(second);
        Test.Int(simulated.LiveSessionCount, 2);
        first.Dispose();
        second.Dispose();
        Test.Int(simulated.LiveSessionCount, 0);
        Test.Bool(Catch<ObjectDisposedException>(() => firstSession.End()) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => secondSession.End()) != null);
    }

    // The simulator holds to what a real runtime does with Meta's headset: one session at a time on an instance.
    public static void ASecondSessionOnOneInstanceIsRefused()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var system = System(instance);
        using var first = system.CreateSession(GraphicsBinding.D3D11(FakeDevice));
        var refused = Catch<XrException>(() => system.CreateSession(GraphicsBinding.D3D11(FakeDevice)));
        Test.Bool(refused?.Result == XrResult.ErrorLimitReached);
        Test.Int(simulated.LiveSessionCount, 1);

        // Another instance has its own, and a session that is gone makes room.
        using var other = Instance(simulated);
        using var otherSession = Session(other);
        Test.Int(simulated.LiveSessionCount, 2);
        first.Dispose();
        using var again = system.CreateSession(GraphicsBinding.D3D11(FakeDevice));
        Test.Int(simulated.LiveSessionCount, 2);
    }

    public static void ALostSessionIsFoundByItsRefreshRate()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        using var session = Session(instance);
        Test.Bool(session.RefreshRate == Headset.RefreshRates[0]);
        simulated.Lose();
        Test.Bool(!session.IsLost);
        Test.Bool(session.RefreshRate == Headset.RefreshRates[0]);
        Test.Bool(session.IsLost);
    }

    public static void ASessionThatFailsToDestroyDoesNotStopTheInstance()
    {
        using var simulated = new SimulatedRuntime(Headset);
        var first = Instance(simulated);
        var second = Instance(simulated);
        var good = Session(first);
        var stubborn = Session(second);
        simulated.FailSessionDestruction = true;

        // The runtime keeps the session it cannot let go of, and the library has let go of it all the same.
        stubborn.Dispose();
        Test.Int(simulated.LiveSessionCount, 2);
        first.Dispose();
        second.Dispose();
        Test.Int(simulated.LiveInstanceCount, 0);
        Test.Bool(Catch<ObjectDisposedException>(() => good.Begin()) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => stubborn.Begin()) != null);
        Test.Bool(simulated.Destroyed[^1] == "xrDestroyInstance");
    }

    public static void ADisposedSessionLeavesItsInstance()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        var session = Session(instance);
        session.Dispose();
        Test.Int(simulated.LiveSessionCount, 0);
        // Events of a session that is gone still reach the program, without a session.
        Test.Bool(instance.PollEvent(out var idle));
        Test.Bool(idle.Kind == XrEventKind.SessionStateChanged && idle.State == SessionState.Idle);
        Test.Bool(idle.Session == null);
    }

    public static void AnInstanceLossIsAnEvent()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = Instance(simulated);
        simulated.LoseInstance();
        Test.Bool(instance.PollEvent(out var loss));
        Test.Bool(loss.Kind == XrEventKind.InstanceLossPending);
        Test.Bool(loss.Time > 0);
    }

    private static XrInstance Instance(SimulatedRuntime simulated)
        => XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D11, XrExtensions.RefreshRate] });

    private static XrSystem System(XrInstance instance)
    {
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
        return system!;
    }

    private static XrSession Session(XrInstance instance) => System(instance).CreateSession(GraphicsBinding.D3D11(FakeDevice));

    // A session that has begun and been told every state up to focused.
    private static XrSession RunningSession(XrInstance instance)
    {
        var session = Session(instance);
        ExpectState(instance, session, SessionState.Idle);
        ExpectState(instance, session, SessionState.Ready);
        session.Begin();
        ExpectState(instance, session, SessionState.Synchronized);
        ExpectState(instance, session, SessionState.Visible);
        ExpectState(instance, session, SessionState.Focused);
        return session;
    }

    private static void ExpectState(XrInstance instance, XrSession session, SessionState expected)
    {
        Test.Bool(instance.PollEvent(out var polled));
        Test.Bool(polled.Kind == XrEventKind.SessionStateChanged);
        Test.Bool(polled.Session == session);
        Test.Bool(polled.State == expected);
        Test.Bool(session.State == expected);
    }

    private static XrResult RawCreate(XrInstance instance, XrSystem system, void* chain, out ulong session)
    {
        var info = new SessionCreateInfo { Type = StructureType.SessionCreateInfo, Next = chain, SystemId = system.Id };
        ulong handle;
        var result = instance.Functions.CreateSession(instance.Handle, &info, &handle);
        session = handle;
        return result;
    }

    private static T? Catch<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return null;
        }
        catch (T exception)
        {
            return exception;
        }
    }
}
