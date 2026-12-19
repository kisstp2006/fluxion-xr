// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Diagnostics;
using Fluxion.Rhi;
using Fluxion.Xr.Simulation;
using RhiFormat = Fluxion.Rhi.Format;

namespace Fluxion.Xr.Check;

/// <summary>One run of the check: finds the runtime, draws a colour into each eye for a while and prints what happened.</summary>
internal sealed class HeadsetCheck(int seconds, bool simulated)
{
    public const int Succeeded = 0;
    public const int Failed = 1;
    public const int NoHeadset = 2;

    private const int EyeCount = 2;
    private const int SimulatedWidth = 1344;
    private const int SimulatedHeight = 1408;
    private const double MillisecondsPerSecond = 1000.0;
    private const double NanosecondsPerMillisecond = 1e6;
    private const int WaitForReadySeconds = 10;
    private const int WaitForStopSeconds = 5;
    private const int PollSleepMilliseconds = 2;
    private const string PoseActionSet = "check";
    private const string PoseAction = "hand_pose";
    private const string RightGripPose = "/user/hand/right/input/grip/pose";

    private static readonly string[] WantedExtensions = [XrExtensions.D3D12, XrExtensions.Depth, XrExtensions.RefreshRate, XrExtensions.TouchPlus];
    private static readonly RhiFormat[] ColorFormats = [RhiFormat.Rgba8UnormSrgb, RhiFormat.Bgra8UnormSrgb];
    private static readonly Color4[] EyeColors = [new(0.8f, 0.1f, 0.1f, 1f), new(0.1f, 0.2f, 0.8f, 1f)];
    private static readonly string[] EyeNames = ["left", "right"];

    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly XrSwapchain[] swapchains = new XrSwapchain[EyeCount];
    private readonly Texture[][] wrapped = new Texture[EyeCount][];
    private readonly ProjectionView[] projection = new ProjectionView[EyeCount];
    private readonly View[] eyes = new View[EyeCount];
    private readonly CommandList commands = new();

    private Device? device;
    private XrSession session = null!;
    private XrSpace local = null!;
    private XrActionSet[] actionSets = [];
    private double lastWaitReturn = -1;
    private double longestGap;
    private int framesEnded;
    private int framesRendered;
    private bool failed;
    private bool fovPrinted;

    /// <summary>Runs the whole check and answers the exit code.</summary>
    public int Run()
    {
        SimulatedRuntime? simulatedRuntime = null;
        try
        {
            XrRuntime runtime;
            if (simulated)
            {
                // The simulated runtime draws into images of the same device the check draws with, so the device comes first.
                device = OpenDevice(0);
                var headset = SimulatedHeadset.Default with
                {
                    RecommendedWidth = SimulatedWidth, RecommendedHeight = SimulatedHeight, MaxWidth = SimulatedWidth, MaxHeight = SimulatedHeight,
                };
                simulatedRuntime = new SimulatedRuntime(headset, new RhiImages(device));
                runtime = simulatedRuntime.Runtime;
                Console.WriteLine("Simulated headset: no real runtime is used.");
            }
            else if (!XrRuntime.TryLoad(out var loaded, out var why))
            {
                Console.WriteLine($"FAILED: no OpenXR runtime can be loaded: {why}");
                return Failed;
            }
            else
            {
                runtime = loaded;
            }
            return Check(runtime);
        }
        finally
        {
            device?.Dispose();
            simulatedRuntime?.Dispose();
        }
    }

    private int Check(XrRuntime runtime)
    {
        XrInstance instance;
        try
        {
            instance = XrInstance.Create(runtime, new InstanceOptions { ApplicationName = "xrcheck", Extensions = WantedExtensions });
        }
        catch (XrException refused) when (refused.Result == XrResult.ErrorRuntimeUnavailable)
        {
            Console.WriteLine($"No headset: the runtime {runtime.Name} is not running ({refused.Message}). Start its app, connect the headset over Link and run again.");
            return NoHeadset;
        }

        using (instance)
        {
            Console.WriteLine($"Runtime: {instance.RuntimeName} {XrVersion.Major(instance.RuntimeVersion)}.{XrVersion.Minor(instance.RuntimeVersion)}.{XrVersion.Patch(instance.RuntimeVersion)}");
            Console.WriteLine($"Extensions enabled: {string.Join(", ", instance.Extensions)}");
            var missing = WantedExtensions.Where(extension => !instance.Has(extension)).ToArray();
            if (missing.Length != 0)
                Console.WriteLine($"Extensions not offered: {string.Join(", ", missing)}");
            if (!instance.Has(XrExtensions.D3D12))
            {
                Console.WriteLine("FAILED: the runtime does not offer Direct3D 12 (XR_KHR_D3D12_enable), which the check draws with.");
                return Failed;
            }

            if (!instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out var result))
            {
                Console.WriteLine($"No headset: the runtime answered {result}. Connect the headset over Link and run again.");
                return NoHeadset;
            }
            Console.WriteLine($"System: {system.Name}");
            var view = system.Views[0];
            Console.WriteLine($"Recommended size per eye: {view.RecommendedWidth} x {view.RecommendedHeight}; at most {view.MaxWidth} x {view.MaxHeight}");

            device ??= OpenDevice(system.D3D12Requirements().AdapterLuid);
            var native = device.Native ?? throw new InvalidOperationException("The graphics device has no Direct3D 12 handles.");
            Console.WriteLine($"Graphics: {device.Info.Renderer} ({device.Info.Backend})");

            session = system.CreateSession(GraphicsBinding.D3D12(native.Device, native.Queue));
            Console.WriteLine($"Swapchain formats: {string.Join(", ", session.SwapchainFormats.ToArray())}");
            Console.WriteLine($"Refresh rates: {(session.RefreshRates.Length == 0 ? "not reported" : string.Join(", ", session.RefreshRates.ToArray()))}");

            // Everything made from here on is let go of in TearDown, whichever step fails: the wrapped images before their swapchains.
            try
            {
                MakeSwapchains(view);
                local = session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
                AttachPoseActions(instance);
                DrawFrames(instance);
                ReportWhileLive(instance);
            }
            finally
            {
                TearDown(instance);
            }
            Console.WriteLine(failed || framesEnded == 0 ? "RESULT: FAILED" : "RESULT: OK");
        }
        return failed || framesEnded == 0 ? Failed : Succeeded;
    }

    private static Device OpenDevice(ulong adapterLuid) => Device.Open(new DeviceDesc { Backend = Backend.D3D12, AdapterLuid = adapterLuid });

    private void MakeSwapchains(ViewConfigurationView view)
    {
        var format = ColorFormats.FirstOrDefault(candidate => session.SwapchainFormats.Contains(device!.NativeFormat(candidate)));
        if (format == RhiFormat.None)
            throw new NotSupportedException("The runtime offers no 8-bit sRGB colour format, which the check draws with.");
        Console.WriteLine($"Swapchain format used: {format}");

        for (var eye = 0; eye < EyeCount; eye++)
        {
            swapchains[eye] = session.CreateSwapchain(new SwapchainDesc
            {
                Usage = SwapchainUsageFlags.ColorAttachment,
                Format = device!.NativeFormat(format),
                Width = view.RecommendedWidth,
                Height = view.RecommendedHeight,
            });
            var images = swapchains[eye].Images;
            wrapped[eye] = new Texture[images.Length];
            for (var index = 0; index < images.Length; index++)
            {
                wrapped[eye][index] = device.Wrap(new OutsideTextureDesc
                {
                    Image = images[index],
                    Texture = new TextureDesc
                    {
                        Dimension = Dimension.D2,
                        Width = view.RecommendedWidth,
                        Height = view.RecommendedHeight,
                        Format = format,
                        Usage = Usage.RenderTarget,
                    },
                    State = OutsideState.RenderTarget,
                }, $"{EyeNames[eye]} eye image {index}");
            }
            projection[eye].Color = new SwapchainSubImage
            {
                Swapchain = swapchains[eye],
                Rect = new Rect2Di { Extent = new Extent2Di { Width = (int)view.RecommendedWidth, Height = (int)view.RecommendedHeight } },
            };
        }
    }

    /// <summary>Attaches one action set with a pose action, so that the runtime can say which controllers it chose.</summary>
    private void AttachPoseActions(XrInstance instance)
    {
        var set = instance.CreateActionSet(PoseActionSet, "Check");
        var action = set.CreateAction(PoseAction, "Hand pose", ActionType.PoseInput);
        instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(action, RightGripPose)]);
        if (instance.Has(XrExtensions.TouchPlus))
            instance.SuggestBindings(XrPaths.MetaTouchPlus, [new ActionBinding(action, RightGripPose)]);
        session.AttachActionSets([set]);
        actionSets = [set];
    }

    private void DrawFrames(XrInstance instance)
    {
        if (!WaitUntil(instance, () => session.State == SessionState.Ready, WaitForReadySeconds))
        {
            Fail($"the session never became ready (it is {session.State}); is the headset on and the runtime's app running?");
            return;
        }
        session.Begin();

        var start = clock.Elapsed.TotalSeconds;
        while (clock.Elapsed.TotalSeconds - start < seconds && !failed)
        {
            DrainEvents(instance);
            if (session.State is SessionState.Stopping or SessionState.Exiting or SessionState.LossPending or SessionState.Idle)
            {
                Fail($"the runtime moved the session to {session.State} before the check was over");
                break;
            }
            var result = RunFrame();
            if (result != XrResult.Success)
                Fail($"a frame ended with {result}");
        }
    }

    private XrResult RunFrame()
    {
        var result = session.WaitFrame(out var state);
        if (result < 0)
            return result;
        NoteWaitReturn(state.PredictedDisplayPeriod);
        result = session.BeginFrame();
        if (result < 0)
            return result;

        session.Layers.Clear();
        if (session.State == SessionState.Focused)
            session.SyncActions(actionSets);
        if (state.ShouldRender)
        {
            framesRendered++;
            result = session.LocateViews(state.PredictedDisplayTime, local, eyes, out _);
            if (result < 0)
                return result;
            PrintFieldsOfViewOnce();
            result = DrawEyes();
            if (result < 0)
                return result;
            for (var eye = 0; eye < EyeCount; eye++)
            {
                projection[eye].Pose = eyes[eye].Pose;
                projection[eye].Fov = eyes[eye].Fov;
            }
            session.Layers.AddProjection(local, projection);
        }

        result = session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque);
        if (result == XrResult.Success)
            framesEnded++;
        return result;
    }

    /// <summary>Clears each eye's next image to its colour with one pass, hands the work to the GPU and gives both images back.</summary>
    private XrResult DrawEyes()
    {
        Span<uint> indexes = stackalloc uint[EyeCount];
        for (var eye = 0; eye < EyeCount; eye++)
        {
            var result = swapchains[eye].Acquire(out indexes[eye]);
            if (result < 0)
                return result;
            result = swapchains[eye].Wait();
            if (result < 0)
                return result;
        }

        commands.Clear();
        for (var eye = 0; eye < EyeCount; eye++)
        {
            var pass = PassDesc.To(wrapped[eye][indexes[eye]]);
            pass.Colors[0].ClearColor = EyeColors[eye];
            commands.BeginPass(pass);
            commands.EndPass();
        }
        device!.Submit(commands);
        device.Flush();

        for (var eye = 0; eye < EyeCount; eye++)
        {
            var result = swapchains[eye].Release();
            if (result < 0)
                return result;
        }
        return XrResult.Success;
    }

    /// <summary>Notes how long it was since the last wait returned; a simulated headset has no display to wait for, so it is paced here.</summary>
    private void NoteWaitReturn(long displayPeriod)
    {
        if (simulated && lastWaitReturn >= 0)
        {
            var wait = displayPeriod / NanosecondsPerMillisecond - (clock.Elapsed.TotalMilliseconds - lastWaitReturn);
            if (wait >= 1)
                Thread.Sleep((int)wait);
        }
        var now = clock.Elapsed.TotalMilliseconds;
        if (lastWaitReturn >= 0)
            longestGap = Math.Max(longestGap, now - lastWaitReturn);
        lastWaitReturn = now;
    }

    private void PrintFieldsOfViewOnce()
    {
        if (fovPrinted)
            return;
        fovPrinted = true;
        for (var eye = 0; eye < EyeCount; eye++)
        {
            var fov = eyes[eye].Fov;
            Console.WriteLine($"Field of view, {EyeNames[eye]} eye (degrees): left {Degrees(fov.AngleLeft):F1}, right {Degrees(fov.AngleRight):F1}, up {Degrees(fov.AngleUp):F1}, down {Degrees(fov.AngleDown):F1}");
        }
    }

    private static double Degrees(float radians) => radians * 180.0 / Math.PI;

    /// <summary>Takes the runtime's events: begins the session when it is ready and ends it when it is told to stop.</summary>
    private void DrainEvents(XrInstance instance)
    {
        while (instance.PollEvent(out var xrEvent))
        {
            if (xrEvent.Kind != XrEventKind.SessionStateChanged || xrEvent.Session != session)
                continue;
            if (xrEvent.State == SessionState.Stopping && session.IsRunning)
                session.End();
        }
    }

    private bool WaitUntil(XrInstance instance, Func<bool> done, int timeoutSeconds)
    {
        var deadline = clock.Elapsed.TotalSeconds + timeoutSeconds;
        while (!done())
        {
            if (clock.Elapsed.TotalSeconds > deadline)
                return false;
            DrainEvents(instance);
            Thread.Sleep(PollSleepMilliseconds);
        }
        return true;
    }

    /// <summary>Asks the runtime to stop, ends the session when it says so, and lets go of everything, the wrapped images before their swapchains.</summary>
    private void TearDown(XrInstance instance)
    {
        try
        {
            if (session.IsRunning)
            {
                session.RequestExit();
                if (!WaitUntil(instance, () => !session.IsRunning || session.IsLost, WaitForStopSeconds))
                    Fail("the runtime did not stop the session when asked");
            }
        }
        catch (XrException exception)
        {
            Fail($"stopping the session: {exception.Message}");
        }

        for (var eye = 0; eye < EyeCount; eye++)
        {
            foreach (var texture in wrapped[eye] ?? [])
                device!.Destroy(texture);
            swapchains[eye]?.Dispose();
        }
    }

    /// <summary>Prints what the session knows while it is still alive; a lost session cannot be asked, and the counts are printed regardless.</summary>
    private void ReportWhileLive(XrInstance instance)
    {
        string profileText;
        try
        {
            var profile = session.IsLost ? 0 : session.CurrentInteractionProfile(instance.StringToPath(XrPaths.RightHand));
            profileText = profile == 0 ? "none yet (no controller is on)" : instance.PathToString(profile);
        }
        catch (XrException refused)
        {
            profileText = $"not available ({refused.Result})";
        }
        Console.WriteLine($"Interaction profile, right hand: {profileText}");
        Console.WriteLine($"Frames ended: {framesEnded}; frames that should render: {framesRendered}; longest gap between WaitFrame returns: {longestGap:F1} ms");
    }

    private void Fail(string reason)
    {
        failed = true;
        Console.WriteLine($"FAILED: {reason}");
    }
}
