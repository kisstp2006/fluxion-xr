// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using Fluxion.Xr.Native;
using Fluxion.Xr.Simulation;

namespace Fluxion.Xr.Tests;

/// <summary>Swapchains, spaces, views and the frame loop, against the simulated runtime.</summary>
internal static unsafe class FrameTest
{
    private const nint FakeDevice = 0x1000;
    private const nint FakeQueue = 0x2000;
    private const nint FakeVulkanInstance = 0x3000;
    private const nint FakeVulkanPhysicalDevice = 0x4000;
    private const long ColorFormat = 29;
    private const long DepthFormat = 40;
    private const int ImagesPerSwapchain = SimulatedRuntime.ImagesPerSwapchain;
    private const int WarmUpFrames = 10;
    private const int MeasuredFrames = 100;
    private const int QuadWidth = 1800;
    private const int QuadHeight = 1000;
    private const float Tolerance = 1e-5f;
    private static readonly long[] Direct3DFormats = [29, 91, 28, 87, 40, 55];
    private static readonly long[] VulkanFormats = [43, 50, 37, 44, 126, 124];

    public static void AFrameGoesRound()
    {
        using var rig = new Rig();
        var views = new ProjectionView[2];
        for (var frame = 0; frame < 3; frame++)
        {
            Test.Bool(RunFrame(rig, views, out var state) == XrResult.Success);
            Test.Bool(state.ShouldRender);
            Test.Int(rig.Simulated.LastFrame.Number, frame + 1);
            Test.Int(rig.Simulated.LastFrame.DisplayTime, state.PredictedDisplayTime);
            Test.Bool(rig.Simulated.LastFrame.BlendMode == EnvironmentBlendMode.Opaque);
            Test.Int(rig.Simulated.LastFrame.LayerCount, 1);
            var layer = rig.Simulated.LastFrame.Layers[0];
            Test.Bool(layer.Kind == SimulatedLayerKind.Projection);
            Test.Bool(layer.Space == ReferenceSpaceType.Local);
            Test.Int(layer.Views.Length, 2);
            foreach (var view in layer.Views)
            {
                Test.Int(view.ColorImageIndex, frame);
                Test.Bool(!view.DepthPresent);
                Test.Int(view.ColorRect.Extent.Width, (int)Headset.RecommendedWidth);
            }
            Test.Bool(layer.Views[0].Fov.AngleLeft == Headset.LeftFov.AngleLeft);
            Test.Bool(layer.Views[1].Fov.AngleRight == Headset.RightFov.AngleRight);
        }
    }

    public static void TheClockMovesByTheDisplayPeriod()
    {
        using var rig = new Rig();
        Test.Bool(rig.Session.WaitFrame(out var first) == XrResult.Success);
        Test.Bool(rig.Session.BeginFrame() == XrResult.Success);
        Test.Bool(rig.Session.WaitFrame(out var second) == XrResult.Success);
        Test.Int(first.PredictedDisplayPeriod, (long)(1e9 / Headset.RefreshRates[0]));
        Test.Int(second.PredictedDisplayTime - first.PredictedDisplayTime, first.PredictedDisplayPeriod);
        Test.Int(rig.Simulated.Time, second.PredictedDisplayTime);

        // A frame is not worth drawing while the headset shows nothing of the program.
        Test.Bool(rig.Session.BeginFrame() == XrResult.FrameDiscarded);
        rig.Simulated.Hide();
        Test.Bool(rig.Instance.PollEvent(out _));
        Test.Bool(rig.Session.WaitFrame(out var hidden) == XrResult.Success);
        Test.Bool(!hidden.ShouldRender);
        Test.Bool(rig.Session.BeginFrame() == XrResult.FrameDiscarded);
        rig.Simulated.Show();
        Test.Bool(rig.Instance.PollEvent(out _));
        Test.Bool(rig.Session.WaitFrame(out var shown) == XrResult.Success && shown.ShouldRender);
    }

    // A real runtime blocks a second xrWaitFrame until the first frame is begun, which on one thread never ends: the simulator
    // answers it instead, so that a program that forgot to begin its frame fails its test.
    public static void AFrameIsBegunBeforeTheNextOneIsWaitedFor()
    {
        using var rig = new Rig();
        Test.Bool(rig.Session.WaitFrame(out _) == XrResult.Success);
        Test.Bool(rig.Session.WaitFrame(out var again) == XrResult.ErrorCallOrderInvalid && again.PredictedDisplayTime == 0);
        Test.Bool(rig.Session.BeginFrame() == XrResult.Success);
        Test.Bool(rig.Session.WaitFrame(out _) == XrResult.Success);
    }

    // Begin and end are required whether or not the frame is drawn: a frame that should not render still goes round with no layers.
    public static void AFrameThatShouldNotRenderStillEnds()
    {
        using var rig = new Rig();
        rig.Simulated.Hide();
        Test.Bool(rig.Instance.PollEvent(out _));
        for (var frame = 0; frame < 3; frame++)
        {
            Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success && !state.ShouldRender);
            Test.Bool(rig.Session.BeginFrame() == XrResult.Success);
            rig.Session.Layers.Clear();
            Test.Bool(rig.Session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);
            Test.Int(rig.Simulated.LastFrame.Number, frame + 1);
            Test.Int(rig.Simulated.LastFrame.LayerCount, 0);
        }
    }

    public static void ViewsSitApartByTheEyeDistance()
    {
        using var rig = new Rig();
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);
        rig.Simulated.Head = new Posef { Orientation = turn, Position = new Vector3(0f, 1.6f, 0f) };

        Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success);
        Test.Bool(rig.Session.BeginFrame() == XrResult.Success);
        Span<View> eyes = stackalloc View[2];
        Test.Bool(rig.Session.LocateViews(state.PredictedDisplayTime, rig.Local, eyes, out var flags) == XrResult.Success);
        var all = ViewStateFlags.OrientationValid | ViewStateFlags.PositionValid | ViewStateFlags.OrientationTracked | ViewStateFlags.PositionTracked;
        Test.Bool(flags == all);

        // Turned a quarter about Y, the head's X axis points down the room's negative Z: the left eye is on the positive side.
        var half = Headset.EyeDistance / 2f;
        Test.Bool(Near(eyes[0].Pose.Position, new Vector3(0f, 1.6f, half)));
        Test.Bool(Near(eyes[1].Pose.Position, new Vector3(0f, 1.6f, -half)));
        Test.Bool(MathF.Abs(Vector3.Distance(eyes[0].Pose.Position, eyes[1].Pose.Position) - Headset.EyeDistance) < Tolerance);
        Test.Bool(MathF.Abs(Quaternion.Dot(eyes[0].Pose.Orientation, turn)) > 1f - Tolerance);
        Test.Bool(MathF.Abs(Quaternion.Dot(eyes[1].Pose.Orientation, turn)) > 1f - Tolerance);
        Test.Bool(eyes[0].Fov.AngleLeft == Headset.LeftFov.AngleLeft && eyes[0].Fov.AngleDown == Headset.LeftFov.AngleDown);
        Test.Bool(eyes[1].Fov.AngleRight == Headset.RightFov.AngleRight && eyes[1].Fov.AngleUp == Headset.RightFov.AngleUp);

        // In the view space the eyes sit on the head's own X axis, however the head is turned.
        using var view = rig.Session.CreateReferenceSpace(ReferenceSpaceType.View, Posef.Identity);
        Test.Bool(rig.Session.LocateViews(state.PredictedDisplayTime, view, eyes, out _) == XrResult.Success);
        Test.Bool(Near(eyes[0].Pose.Position, new Vector3(-half, 0f, 0f)));
        Test.Bool(Near(eyes[1].Pose.Position, new Vector3(half, 0f, 0f)));

        // Too few entries is answered, not thrown.
        Test.Bool(rig.Session.LocateViews(state.PredictedDisplayTime, rig.Local, eyes[..1], out _) == XrResult.ErrorSizeInsufficient);
        Test.Bool(rig.Session.LocateViews(0, rig.Local, eyes, out _) == XrResult.ErrorTimeInvalid);
    }

    // A longer span than the eyes need is a correct two-call capacity: the eyes fill its start and the rest is left alone.
    public static void AGenerousViewSpanIsClamped()
    {
        using var rig = new Rig();
        Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success && rig.Session.BeginFrame() == XrResult.Success);
        var marker = new View { Pose = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(9f, 9f, 9f) } };
        var views = new View[6];
        Array.Fill(views, marker);
        Test.Bool(rig.Session.LocateViews(state.PredictedDisplayTime, rig.Local, views, out var flags) == XrResult.Success);
        Test.Bool(flags != ViewStateFlags.None);
        Test.Bool(views[0].Pose.Position != marker.Pose.Position && views[1].Pose.Position != marker.Pose.Position);
        Test.Bool(views[2].Pose.Position == marker.Pose.Position && views[5].Pose.Position == marker.Pose.Position);
    }

    // A layer that cannot be added leaves nothing behind: a swapchain it named earlier must not make a later frame look like it names a dead one.
    public static void ARefusedLayerLeavesNoOwnerBehind()
    {
        using var rig = new Rig(quad: true);
        var session = rig.Session;
        using var temporary = session.CreateSwapchain(new SwapchainDesc { Format = ColorFormat, Width = 64, Height = 64 });
        var views = new ProjectionView[2];
        for (var eye = 0; eye < 2; eye++)
            views[eye].Color = new SwapchainSubImage { Swapchain = eye == 0 ? rig.Colors[0] : temporary, Rect = FullRect };
        var gone = session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
        gone.Dispose();

        session.Layers.Clear();
        Test.Bool(Catch<ObjectDisposedException>(() => session.Layers.AddProjection(gone, views)) != null);
        Test.Int(session.Layers.Count, 0);
        Test.Bool(Catch<ObjectDisposedException>(() => session.Layers.AddQuad(gone, new SwapchainSubImage { Swapchain = temporary }, Posef.Identity, Vector2.One)) != null);
        Test.Int(session.Layers.Count, 0);

        // The temporary swapchain is gone, and a frame of live objects only still goes through.
        temporary.Dispose();
        var image = new SwapchainSubImage { Swapchain = rig.Quad, Rect = FullRect };
        session.Layers.AddQuad(rig.Local, image, Posef.Identity, Vector2.One);
        Test.Bool(session.WaitFrame(out var state) == XrResult.Success && session.BeginFrame() == XrResult.Success);
        Test.Bool(Draw(rig.Quad!) == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);
    }

    public static void DepthReachesTheLayer()
    {
        using var rig = new Rig(depth: true);
        var views = new ProjectionView[2];
        for (var eye = 0; eye < 2; eye++)
        {
            views[eye].MinDepth = 0f;
            views[eye].MaxDepth = 1f;
            views[eye].NearZ = 0.1f + eye;
            views[eye].FarZ = 100f + eye;
        }
        Test.Bool(RunFrame(rig, views, out _, depth: true) == XrResult.Success);
        var recorded = rig.Simulated.LastFrame.Layers[0].Views;
        for (var eye = 0; eye < 2; eye++)
        {
            Test.Bool(recorded[eye].DepthPresent);
            Test.Bool(recorded[eye].NearZ == 0.1f + eye && recorded[eye].FarZ == 100f + eye);
            Test.Bool(recorded[eye].MinDepth == 0f && recorded[eye].MaxDepth == 1f);
            Test.Int(recorded[eye].DepthImageIndex, 0);
        }

        // A depth image that was not drawn is refused by the runtime like a colour image.
        rig.Session.Layers.Clear();
        Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success && rig.Session.BeginFrame() == XrResult.Success);
        Test.Bool(Draw(rig.Colors[0]) == XrResult.Success && Draw(rig.Colors[1]) == XrResult.Success);
        Fill(rig, views, state.PredictedDisplayTime);
        views[0].Depth = new SwapchainSubImage { Swapchain = rig.Depths[0], Rect = FullRect };
        views[1].Depth = new SwapchainSubImage { Swapchain = rig.Depths[1], Rect = FullRect };
        rig.Session.Layers.AddProjection(rig.Local, views);
        Test.Bool(rig.Session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorLayerInvalid);
    }

    public static void DepthNeedsItsExtension()
    {
        using var rig = new Rig();
        var views = new ProjectionView[2];
        Fill(rig, views, 1);
        views[1].Depth = new SwapchainSubImage { Swapchain = rig.Colors[0], Rect = FullRect };
        var refused = Catch<InvalidOperationException>(() => rig.Session.Layers.AddProjection(rig.Local, views));
        Test.Contains(refused?.Message, XrExtensions.Depth);
        Test.Int(rig.Session.Layers.Count, 0);
    }

    public static void AQuadKeepsItsPlace()
    {
        using var rig = new Rig(quad: true);
        var pose = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(0f, 0f, -2.5f) };
        var image = new SwapchainSubImage { Swapchain = rig.Quad, Rect = new Rect2Di { Extent = new Extent2Di { Width = QuadWidth, Height = QuadHeight } } };

        Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success);
        Test.Bool(rig.Session.BeginFrame() == XrResult.Success);
        Test.Bool(Draw(rig.Quad!) == XrResult.Success);
        rig.Session.Layers.Clear();
        rig.Session.Layers.AddQuad(rig.Local, image, pose, new Vector2(2.4f, 1.35f), EyeVisibility.Left, CompositionLayerFlags.BlendTextureSourceAlpha);
        Test.Int(rig.Session.Layers.Count, 1);
        Test.Bool(rig.Session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);

        var layer = rig.Simulated.LastFrame.Layers[0];
        Test.Bool(layer.Kind == SimulatedLayerKind.Quad);
        Test.Bool(layer.Space == ReferenceSpaceType.Local);
        Test.Bool(layer.QuadPose.Position == pose.Position && layer.QuadPose.Orientation == pose.Orientation);
        Test.Bool(layer.QuadSize == new Vector2(2.4f, 1.35f));
        Test.Bool(layer.Eyes == EyeVisibility.Left);
        Test.Bool(layer.Flags == CompositionLayerFlags.BlendTextureSourceAlpha);
        Test.Int(layer.QuadRect.Extent.Width, QuadWidth);
        Test.Int(layer.QuadImageIndex, 0);

        // A quad beside a projection: both are kept, in the order they were added.
        var views = new ProjectionView[2];
        Test.Bool(RunFrame(rig, views, out _, quad: true) == XrResult.Success);
        Test.Int(rig.Simulated.LastFrame.LayerCount, 2);
        Test.Bool(rig.Simulated.LastFrame.Layers[0].Kind == SimulatedLayerKind.Projection);
        Test.Bool(rig.Simulated.LastFrame.Layers[1].Kind == SimulatedLayerKind.Quad);
        Test.Int(rig.Simulated.LastFrame.Layers[1].QuadImageIndex, 1);
    }

    public static void TheOrderIsKept()
    {
        using var rig = new Rig();
        var swapchain = rig.Colors[0];

        // Images: acquire, then wait, then release.
        Test.Bool(swapchain.Wait() == XrResult.ErrorCallOrderInvalid);
        Test.Bool(swapchain.Release() == XrResult.ErrorCallOrderInvalid);
        Test.Bool(swapchain.Acquire(out var index) == XrResult.Success && index == 0);
        Test.Bool(swapchain.Release() == XrResult.ErrorCallOrderInvalid);
        Test.Bool(swapchain.Wait() == XrResult.Success);
        Test.Bool(swapchain.Wait() == XrResult.ErrorCallOrderInvalid);
        Test.Bool(swapchain.Release() == XrResult.Success);
        Test.Bool(swapchain.Release() == XrResult.ErrorCallOrderInvalid);

        // All the images can be taken at once, and no more; they come back in the order they were taken.
        for (var taken = 0; taken < ImagesPerSwapchain; taken++)
            Test.Bool(swapchain.Acquire(out index) == XrResult.Success && index == (taken + 1) % ImagesPerSwapchain);
        Test.Bool(swapchain.Acquire(out _) == XrResult.ErrorCallOrderInvalid);
        for (var given = 0; given < ImagesPerSwapchain; given++)
            Test.Bool(swapchain.Wait() == XrResult.Success && swapchain.Release() == XrResult.Success);

        // Frames: wait, begin, end.
        var session = rig.Session;
        Test.Bool(session.BeginFrame() == XrResult.ErrorCallOrderInvalid);
        Test.Bool(session.EndFrame(1, EnvironmentBlendMode.Opaque) == XrResult.ErrorCallOrderInvalid);
        Test.Bool(session.WaitFrame(out var state) == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorCallOrderInvalid);
        Test.Bool(session.BeginFrame() == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime + 1, EnvironmentBlendMode.Opaque) == XrResult.ErrorTimeInvalid);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Additive) == XrResult.ErrorEnvironmentBlendModeUnsupported);

        // A layer shows an image that was released. The second eye's swapchain had none released, then one taken and not given back.
        var views = new ProjectionView[2];
        Fill(rig, views, state.PredictedDisplayTime);
        session.Layers.Clear();
        session.Layers.AddProjection(rig.Local, views);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorLayerInvalid);
        Test.Int(rig.Simulated.LastFrame.Number, 0);
        Test.Bool(rig.Colors[1].Acquire(out _) == XrResult.Success && rig.Colors[1].Wait() == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorLayerInvalid);
        Test.Bool(rig.Colors[1].Release() == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);

        // The next frame needs its images released again.
        Test.Bool(session.WaitFrame(out state) == XrResult.Success && session.BeginFrame() == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorLayerInvalid);

        // A second begin without an end drops the frame in flight and says so.
        Test.Bool(session.WaitFrame(out _) == XrResult.Success);
        Test.Bool(session.BeginFrame() == XrResult.FrameDiscarded);
    }

    public static void TheRuntimeRefusesWhatTheLibraryAllows()
    {
        using var rig = new Rig();
        var session = rig.Session;
        Test.Bool(session.WaitFrame(out var state) == XrResult.Success);
        Test.Bool(session.BeginFrame() == XrResult.Success);
        Test.Bool(Draw(rig.Colors[0]) == XrResult.Success && Draw(rig.Colors[1]) == XrResult.Success);

        // A projection with one view; a rectangle larger than the swapchain; more layers than the system has.
        var views = new ProjectionView[2];
        Fill(rig, views, state.PredictedDisplayTime);
        session.Layers.Clear();
        session.Layers.AddProjection(rig.Local, views.AsSpan(0, 1));
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorValidationFailure);

        views[1].Color.Rect = new Rect2Di { Extent = new Extent2Di { Width = (int)Headset.RecommendedWidth + 1, Height = 1 } };
        session.Layers.Clear();
        session.Layers.AddProjection(rig.Local, views);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorSwapchainRectInvalid);

        var pointers = stackalloc CompositionLayerBaseHeader*[SimulatedFrame.MaxLayers + 1];
        var info = new FrameEndInfo
        {
            Type = StructureType.FrameEndInfo,
            DisplayTime = state.PredictedDisplayTime,
            EnvironmentBlendMode = EnvironmentBlendMode.Opaque,
            LayerCount = SimulatedFrame.MaxLayers + 1,
            Layers = pointers,
        };
        Test.Bool(rig.Instance.Functions.EndFrame(session.Handle, &info) == XrResult.ErrorLayerLimitExceeded);
        Test.Int(rig.Simulated.LastFrame.Number, 0);

        // The library keeps to the system's limit by itself.
        session.Layers.Clear();
        var image = new SwapchainSubImage { Swapchain = rig.Colors[0], Rect = FullRect };
        for (var count = 0; count < SimulatedFrame.MaxLayers; count++)
            session.Layers.AddQuad(rig.Local, image, Posef.Identity, Vector2.One);
        Test.Bool(Catch<InvalidOperationException>(() => session.Layers.AddQuad(rig.Local, image, Posef.Identity, Vector2.One)) != null);
        Test.Int(session.Layers.Count, SimulatedFrame.MaxLayers);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);
        Test.Int(rig.Simulated.LastFrame.LayerCount, SimulatedFrame.MaxLayers);
    }


    public static void ALayerNeverNamesADeadObject()
    {
        using var rig = new Rig(quad: true);
        var session = rig.Session;
        var image = new SwapchainSubImage { Swapchain = rig.Quad, Rect = new Rect2Di { Extent = new Extent2Di { Width = QuadWidth, Height = QuadHeight } } };
        var hud = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(0f, 0f, -1f) };

        // A quad that stays in the frame from one frame to the next.
        session.Layers.Clear();
        session.Layers.AddQuad(rig.Local, image, hud, Vector2.One);
        Test.Bool(session.WaitFrame(out var state) == XrResult.Success && session.BeginFrame() == XrResult.Success);
        Test.Bool(Draw(rig.Quad!) == XrResult.Success);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);

        // The swapchain is made again, say for a new resolution: the old quad names a dead handle and must not reach the runtime.
        rig.Quad!.Dispose();
        Test.Bool(session.WaitFrame(out state) == XrResult.Success && session.BeginFrame() == XrResult.Success);
        var calls = rig.Simulated.EndFrameCalls;
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorHandleInvalid);
        Test.Int(rig.Simulated.EndFrameCalls, calls);

        // Taking the layer out lets the frame through again; so does a layer of the new swapchain.
        session.Layers.Clear();
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);

        // The same for a space.
        using var space = session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
        using var swapchain = session.CreateSwapchain(new SwapchainDesc { Format = ColorFormat, Width = 64, Height = 64 });
        var small = new SwapchainSubImage { Swapchain = swapchain, Rect = new Rect2Di { Extent = new Extent2Di { Width = 64, Height = 64 } } };
        session.Layers.AddQuad(space, small, hud, Vector2.One);
        space.Dispose();
        Test.Bool(session.WaitFrame(out state) == XrResult.Success && session.BeginFrame() == XrResult.Success);
        Test.Bool(Draw(swapchain) == XrResult.Success);
        calls = rig.Simulated.EndFrameCalls;
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.ErrorHandleInvalid);
        Test.Int(rig.Simulated.EndFrameCalls, calls);
        session.Layers.Clear();
        session.Layers.AddQuad(rig.Local, small, hud, Vector2.One);
        Test.Bool(session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == XrResult.Success);
    }

    public static void ASteadyFrameAllocatesNothing()
    {
        using var rig = new Rig();
        var views = new ProjectionView[2];
        for (var frame = 0; frame < WarmUpFrames; frame++)
            Test.Bool(PollStateChanges(rig) && RunFrame(rig, views, out _) == XrResult.Success);

        var failures = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < MeasuredFrames; frame++)
            if (!PollStateChanges(rig) || RunFrame(rig, views, out _) != XrResult.Success)
                failures++;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Test.Int(failures, 0);
        Test.Note($"{allocated} bytes allocated over {MeasuredFrames} frames");
        Test.Int(allocated, 0);
    }

    public static void ALostSessionNeverThrowsInAFrame()
    {
        using var rig = new Rig();
        var views = new ProjectionView[2];
        Test.Bool(RunFrame(rig, views, out _) == XrResult.Success);
        Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success);
        Test.Bool(rig.Session.BeginFrame() == XrResult.Success);
        Test.Bool(rig.Session.IsRunning);

        rig.Simulated.Lose();
        var lost = XrResult.ErrorSessionLost;
        Span<View> eyes = stackalloc View[2];
        Test.Bool(rig.Colors[0].Acquire(out var index) == lost && index == 0);
        Test.Bool(rig.Session.IsLost);
        Test.Bool(!rig.Session.IsRunning);
        Test.Bool(rig.Colors[0].Wait() == lost);
        Test.Bool(rig.Colors[0].Release() == lost);
        Test.Bool(rig.Session.LocateViews(state.PredictedDisplayTime, rig.Local, eyes, out var flags) == lost && flags == ViewStateFlags.None);
        Test.Bool(rig.Local.Locate(rig.Local, state.PredictedDisplayTime, out var location) == lost && location.Flags == SpaceLocationFlags.None);
        Fill(rig, views, state.PredictedDisplayTime);
        rig.Session.Layers.Clear();
        rig.Session.Layers.AddProjection(rig.Local, views);
        Test.Bool(rig.Session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == lost);
        Test.Bool(rig.Session.WaitFrame(out var after) == lost && after.PredictedDisplayTime == 0);
        Test.Bool(rig.Session.BeginFrame() == lost);
        Test.Bool(RunFrame(rig, views, out _) == lost);

        // Everything can still be let go of, children first, and again.
        foreach (var swapchain in rig.Colors)
            swapchain.Dispose();
        rig.Local.Dispose();
        rig.Session.Dispose();
        rig.Session.Dispose();
        Test.Int(rig.Simulated.LiveSessionCount, 0);
        Test.Bool(Catch<ObjectDisposedException>(() => rig.Session.WaitFrame(out _)) != null);
    }

    public static void ALossTheSessionWasToldOfIsNoDifferent()
    {
        using var rig = new Rig();
        rig.Simulated.Lose();
        Test.Bool(rig.Instance.PollEvent(out var polled) && polled.State == SessionState.LossPending);
        Test.Bool(rig.Session.IsLost);
        Test.Bool(!rig.Session.IsRunning);
        Test.Bool(rig.Session.WaitFrame(out _) == XrResult.ErrorSessionLost);
        var refused = Catch<XrException>(() => rig.Session.CreateSwapchain(new SwapchainDesc { Format = ColorFormat, Width = 8, Height = 8 }));
        Test.Bool(refused?.Result == XrResult.ErrorSessionLost);
    }

    // The runtime goes away at once after LoseInstance: the loss-pending event can still be polled, and then every call of the loop answers
    // ErrorInstanceLost without throwing, turning both the session and the instance lost.
    public static void AnInstanceLossNeverThrowsInAFrame()
    {
        using var rig = new Rig();
        var views = new ProjectionView[2];
        Test.Bool(RunFrame(rig, views, out _) == XrResult.Success);
        Test.Bool(rig.Session.WaitFrame(out var state) == XrResult.Success && rig.Session.BeginFrame() == XrResult.Success);
        Test.Bool(!rig.Instance.IsLost);

        rig.Simulated.LoseInstance();
        Test.Bool(rig.Instance.PollEvent(out var pending) && pending.Kind == XrEventKind.InstanceLossPending);
        Test.Bool(!rig.Instance.PollEvent(out _));
        Test.Bool(rig.Instance.IsLost);

        var lost = XrResult.ErrorInstanceLost;
        Span<View> eyes = stackalloc View[2];
        Test.Bool(rig.Colors[0].Acquire(out var index) == lost && index == 0);
        Test.Bool(rig.Session.IsLost && !rig.Session.IsRunning);
        Test.Bool(rig.Colors[0].Wait() == lost);
        Test.Bool(rig.Colors[0].Release() == lost);
        Test.Bool(rig.Session.LocateViews(state.PredictedDisplayTime, rig.Local, eyes, out _) == lost);
        Test.Bool(rig.Local.Locate(rig.Local, state.PredictedDisplayTime, out _) == lost);
        Test.Bool(rig.Session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque) == lost);
        Test.Bool(rig.Session.WaitFrame(out _) == lost);
        Test.Bool(rig.Session.BeginFrame() == lost);
        Test.Bool(RunFrame(rig, views, out _) == lost);
        Test.Bool(rig.Session.SyncActions([]) == lost);
        Test.Bool(!rig.Instance.PollEvent(out _));

        // Everything can still be let go of.
        foreach (var swapchain in rig.Colors)
            swapchain.Dispose();
        rig.Local.Dispose();
        rig.Session.Dispose();
        Test.Int(rig.Simulated.LiveSessionCount, 0);
    }

    // A frame loop that polls first finds the loss from the poll alone, with no session call needed.
    public static void AnInstanceLossIsFoundByPolling()
    {
        using var rig = new Rig();
        rig.Simulated.LoseInstance();
        Test.Bool(rig.Instance.PollEvent(out var pending) && pending.Kind == XrEventKind.InstanceLossPending);
        Test.Bool(!rig.Instance.IsLost);
        Test.Bool(!rig.Instance.PollEvent(out _));
        Test.Bool(rig.Instance.IsLost);
        Test.Bool(!rig.Session.IsLost);
        Test.Bool(rig.Session.WaitFrame(out _) == XrResult.ErrorInstanceLost && rig.Session.IsLost);
    }

    public static void EveryApiHasItsFormatsAndImages()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D11, XrExtensions.D3D12, XrExtensions.Vulkan2] });
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
        var bindings = new[]
        {
            (GraphicsBinding.D3D11(FakeDevice), Direct3DFormats),
            (GraphicsBinding.D3D12(FakeDevice, FakeQueue), Direct3DFormats),
            (GraphicsBinding.Vulkan(FakeVulkanInstance, FakeVulkanPhysicalDevice, FakeDevice, 0, 0), VulkanFormats),
        };
        foreach (var (binding, formats) in bindings)
        {
            using var session = system!.CreateSession(binding);
            Test.Bool(session.SwapchainFormats.SequenceEqual(formats));
            var desc = new SwapchainDesc { Usage = SwapchainUsageFlags.ColorAttachment | SwapchainUsageFlags.Sampled, Format = formats[0], Width = 64, Height = 32 };
            using var swapchain = session.CreateSwapchain(desc);
            Test.Int(swapchain.Images.Length, ImagesPerSwapchain);
            Test.Bool(swapchain.Images.ToArray().Distinct().Count() == ImagesPerSwapchain && !swapchain.Images.Contains(0));

            // What was left 0 means 1, and what was asked is kept.
            Test.Int(swapchain.Desc.SampleCount, 1);
            Test.Int(swapchain.Desc.FaceCount, 1);
            Test.Int(swapchain.Desc.ArraySize, 1);
            Test.Int(swapchain.Desc.MipCount, 1);
            Test.Int(swapchain.Desc.Width, 64);
            Test.Bool(swapchain.Desc.Usage == desc.Usage && swapchain.Desc.Format == desc.Format);

            // The runtime refuses a format of the other API, and sizes it cannot make.
            var other = binding.Api == GraphicsApi.Vulkan ? Direct3DFormats[0] : VulkanFormats[0];
            var otherFormat = desc;
            otherFormat.Format = other;
            Test.Bool(Catch<XrException>(() => session.CreateSwapchain(otherFormat))?.Result == XrResult.ErrorSwapchainFormatUnsupported);
            var noWidth = desc;
            noWidth.Width = 0;
            Test.Bool(Catch<XrException>(() => session.CreateSwapchain(noWidth))?.Result == XrResult.ErrorValidationFailure);
            var twoFaces = desc;
            twoFaces.FaceCount = 2;
            Test.Bool(Catch<XrException>(() => session.CreateSwapchain(twoFaces))?.Result == XrResult.ErrorValidationFailure);
        }
        Test.Int(simulated.LiveSessionCount, 0);
    }

    public static void SpacesKnowTheirPlaces()
    {
        using var rig = new Rig();
        var session = rig.Session;
        var expected = new[] { ReferenceSpaceType.View, ReferenceSpaceType.Local, ReferenceSpaceType.Stage };
        Test.Bool(session.ReferenceSpaces.SequenceEqual(expected));
        Test.Bool(rig.Local.Type == ReferenceSpaceType.Local);

        // A space 2.5 m ahead of the head, in the view space, is where the head looks from wherever the head is.
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);
        rig.Simulated.Head = new Posef { Orientation = turn, Position = new Vector3(1f, 1.6f, 0f) };
        var ahead = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(0f, 0f, -2.5f) };
        using var view = session.CreateReferenceSpace(ReferenceSpaceType.View, ahead);
        Test.Bool(session.WaitFrame(out var state) == XrResult.Success);
        Test.Bool(view.Locate(rig.Local, state.PredictedDisplayTime, out var inRoom) == XrResult.Success);
        Test.Bool(Near(inRoom.Pose.Position, new Vector3(1f - 2.5f, 1.6f, 0f)));
        var valid = SpaceLocationFlags.OrientationValid | SpaceLocationFlags.PositionValid;
        Test.Bool((inRoom.Flags & valid) == valid);
        Test.Bool(MathF.Abs(Quaternion.Dot(inRoom.Pose.Orientation, turn)) > 1f - Tolerance);

        // Seen from itself a space is at its origin, and seen from a space that is offset the offset is undone.
        Test.Bool(view.Locate(view, state.PredictedDisplayTime, out var home) == XrResult.Success);
        Test.Bool(Near(home.Pose.Position, Vector3.Zero));
        var step = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(0f, 0f, 1f) };
        using var offset = session.CreateReferenceSpace(ReferenceSpaceType.Stage, step);
        Test.Bool(rig.Local.Locate(offset, state.PredictedDisplayTime, out var back) == XrResult.Success);
        Test.Bool(Near(back.Pose.Position, new Vector3(0f, 0f, -1f)));

        // The runtime refuses what it has no space for, a pose that is nothing, and a time before the clock started.
        Test.Bool(Catch<XrException>(() => session.CreateReferenceSpace(ReferenceSpaceType.LocalFloor, Posef.Identity))?.Result == XrResult.ErrorReferenceSpaceUnsupported);
        Test.Bool(Catch<XrException>(() => session.CreateReferenceSpace(ReferenceSpaceType.Local, default))?.Result == XrResult.ErrorPoseInvalid);
        Test.Bool(view.Locate(rig.Local, 0, out _) == XrResult.ErrorTimeInvalid);
        Test.Bool(Catch<ArgumentNullException>(() => view.Locate(null!, 1, out _)) != null);

        // The headset has a play area.
        Test.Bool(session.TryGetStageBounds(out var bounds) && bounds == new Vector2(3f, 2.5f));
    }

    public static void ABareHeadsetHasNoStageBounds()
    {
        using var simulated = new SimulatedRuntime(Headset with { StageBounds = null });
        using var instance = Rig.MakeInstance(simulated, depth: false);
        using var session = Rig.MakeSession(instance);
        Test.Bool(!session.TryGetStageBounds(out var none) && none == Vector2.Zero);
    }

    public static void DisposingTakesTheChildrenFirst()
    {
        var images = new RecordingImages();
        using var simulated = new SimulatedRuntime(Headset, images);
        var instance = Rig.MakeInstance(simulated, depth: false);
        var session = Rig.MakeSession(instance);
        var first = session.CreateSwapchain(new SwapchainDesc { Format = ColorFormat, Width = 16, Height = 16 });
        var second = session.CreateSwapchain(new SwapchainDesc { Format = ColorFormat, Width = 16, Height = 16 });
        var space = session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
        Test.Int(images.Created, 2);
        Test.Bool(images.LastBinding.Api == GraphicsApi.D3D12 && images.LastBinding.Queue == FakeQueue && images.LastBinding.Device == FakeDevice);
        var handles = new nint[] { 0xA01, 0xA02, 0xA03 };
        Test.Bool(first.Images.SequenceEqual(handles));

        first.Dispose();
        first.Dispose();
        Test.Int(images.Destroyed, 1);
        Test.Bool(Catch<ObjectDisposedException>(() => first.Acquire(out _)) != null);

        // The session takes what is left with it, and the instance takes the session.
        instance.Dispose();
        Test.Int(images.Destroyed, 2);
        Test.Bool(Catch<ObjectDisposedException>(() => second.Wait()) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => space.Locate(space, 1, out _)) != null);
        Test.Int(simulated.LiveInstanceCount, 0);
        // Children first, the newest first: the space, then the swapchain made before it, then the session, then the instance.
        Test.Bool(simulated.Destroyed.SequenceEqual(["xrDestroySwapchain", "xrDestroySpace", "xrDestroySwapchain", "xrDestroySession", "xrDestroyInstance"]));

        // Swapchains still alive when the runtime goes give their images back to their owner.
        var other = Rig.MakeInstance(simulated, depth: false);
        var otherSession = Rig.MakeSession(other);
        otherSession.CreateSwapchain(new SwapchainDesc { Format = ColorFormat, Width = 16, Height = 16 });
        simulated.Dispose();
        Test.Int(images.Destroyed, 3);
    }

    // The headset the tests run on.
    private static SimulatedHeadset Headset => SimulatedHeadset.Default;

    private static Rect2Di FullRect => new() { Extent = new Extent2Di { Width = (int)Headset.RecommendedWidth, Height = (int)Headset.RecommendedHeight } };

    // Takes an image of the swapchain: acquire, wait, release.
    private static XrResult Draw(XrSwapchain swapchain)
    {
        var result = swapchain.Acquire(out _);
        if (result < 0)
            return result;
        result = swapchain.Wait();
        if (result < 0)
            return result;
        return swapchain.Release();
    }

    // The colour part of the projection views of a frame: each eye's own swapchain, as located. The depth is left as the caller set it.
    private static void Fill(Rig rig, Span<ProjectionView> views, long displayTime)
    {
        Span<View> eyes = stackalloc View[2];
        rig.Session.LocateViews(displayTime, rig.Local, eyes, out _);
        for (var eye = 0; eye < 2; eye++)
        {
            views[eye].Pose = eyes[eye].Pose;
            views[eye].Fov = eyes[eye].Fov;
            views[eye].Color = new SwapchainSubImage { Swapchain = rig.Colors[eye], Rect = FullRect };
        }
    }

    // What a program does at the top of every frame: poll until the runtime has nothing more. Two state changes come in each time, so the
    // measured frames deliver events as well as ask for them. False when an event did not come or the session did not end up focused.
    internal static bool PollStateChanges(Rig rig)
    {
        rig.Simulated.Unfocus();
        rig.Simulated.Focus();
        var events = 0;
        while (rig.Instance.PollEvent(out _))
            events++;
        return events == 2 && rig.Session.State == SessionState.Focused;
    }

    // The whole loop of one frame. It stops at the first call that fails and gives its result.
    internal static XrResult RunFrame(Rig rig, Span<ProjectionView> views, out FrameState state, bool depth = false, bool quad = false)
    {
        var session = rig.Session;
        var result = session.WaitFrame(out state);
        if (result < 0)
            return result;
        result = session.BeginFrame();
        if (result < 0)
            return result;
        Span<View> eyes = stackalloc View[2];
        result = session.LocateViews(state.PredictedDisplayTime, rig.Local, eyes, out _);
        if (result < 0)
            return result;

        session.Layers.Clear();
        for (var eye = 0; eye < 2; eye++)
        {
            result = Draw(rig.Colors[eye]);
            if (result < 0)
                return result;
            views[eye].Pose = eyes[eye].Pose;
            views[eye].Fov = eyes[eye].Fov;
            views[eye].Color = new SwapchainSubImage { Swapchain = rig.Colors[eye], Rect = FullRect };
            if (depth)
            {
                result = Draw(rig.Depths[eye]);
                if (result < 0)
                    return result;
                views[eye].Depth = new SwapchainSubImage { Swapchain = rig.Depths[eye], Rect = FullRect };
            }
        }
        session.Layers.AddProjection(rig.Local, views);
        if (quad)
        {
            result = Draw(rig.Quad!);
            if (result < 0)
                return result;
            var image = new SwapchainSubImage { Swapchain = rig.Quad, Rect = FullRect };
            session.Layers.AddQuad(rig.Local, image, Posef.Identity, Vector2.One);
        }
        return session.EndFrame(state.PredictedDisplayTime, EnvironmentBlendMode.Opaque);
    }

    private static bool Near(Vector3 actual, Vector3 expected) => Vector3.Distance(actual, expected) < Tolerance;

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

    // A running, focused session on Direct3D 12 with a Local space and a colour swapchain for each eye, and, when asked, a depth
    // swapchain for each eye and one for a quad.
    internal sealed class Rig : IDisposable
    {
        public Rig(bool depth = false, bool quad = false, bool touchPlus = false, bool visibilityMask = false)
        {
            Simulated = new SimulatedRuntime(Headset);
            try
            {
                Instance = MakeInstance(Simulated, depth, touchPlus, visibilityMask);
                Session = MakeSession(Instance);
                while (Session.State != SessionState.Ready)
                    Test.Bool(Instance.PollEvent(out _));
                Session.Begin();
                while (Instance.PollEvent(out _))
                {
                }
                Test.Bool(Session.State == SessionState.Focused);

                Local = Session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
                Colors = [MakeSwapchain(ColorFormat, SwapchainUsageFlags.ColorAttachment), MakeSwapchain(ColorFormat, SwapchainUsageFlags.ColorAttachment)];
                if (depth)
                    Depths = [MakeSwapchain(DepthFormat, SwapchainUsageFlags.DepthStencilAttachment), MakeSwapchain(DepthFormat, SwapchainUsageFlags.DepthStencilAttachment)];
                if (quad)
                    Quad = MakeSwapchain(ColorFormat, SwapchainUsageFlags.ColorAttachment);
            }
            catch
            {
                // The simulator is one at a time: one failed set-up must not fail every test after it.
                Release();
                throw;
            }
        }

        public SimulatedRuntime Simulated { get; }
        public XrInstance Instance { get; }
        public XrSession Session { get; }
        public XrSpace Local { get; }
        public XrSwapchain[] Colors { get; }
        public XrSwapchain[] Depths { get; } = [];
        public XrSwapchain? Quad { get; }

        public static XrInstance MakeInstance(SimulatedRuntime simulated, bool depth, bool touchPlus = false, bool visibilityMask = false)
        {
            var extensions = new List<string> { XrExtensions.D3D12 };
            if (depth)
                extensions.Add(XrExtensions.Depth);
            if (touchPlus)
                extensions.Add(XrExtensions.TouchPlus);
            if (visibilityMask)
                extensions.Add(XrExtensions.VisibilityMask);
            if (simulated.Extensions.Contains(XrExtensions.HandTracking))
                extensions.Add(XrExtensions.HandTracking);
            return XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = extensions });
        }

        public static XrSession MakeSession(XrInstance instance)
        {
            Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
            return system!.CreateSession(GraphicsBinding.D3D12(FakeDevice, FakeQueue));
        }

        public void Dispose() => Release();

        private void Release()
        {
            try
            {
                Instance?.Dispose();
            }
            finally
            {
                Simulated.Dispose();
            }
        }

        private XrSwapchain MakeSwapchain(long format, SwapchainUsageFlags usage)
            => Session.CreateSwapchain(new SwapchainDesc { Usage = usage, Format = format, Width = Headset.RecommendedWidth, Height = Headset.RecommendedHeight });
    }

    // Images that count what is made and destroyed and hand out known handles.
    private sealed class RecordingImages : ISimulatedImages
    {
        private nint next = 0xA00;

        public int Created { get; private set; }
        public int Destroyed { get; private set; }
        public GraphicsBinding LastBinding { get; private set; }

        public void Create(GraphicsBinding binding, in SwapchainDesc desc, Span<nint> images)
        {
            Created++;
            LastBinding = binding;
            for (var index = 0; index < images.Length; index++)
                images[index] = ++next;
        }

        public void Destroy(GraphicsBinding binding, ReadOnlySpan<nint> images) => Destroyed++;
    }
}
