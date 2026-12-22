// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using System.Runtime.InteropServices;
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

// The simulated runtime's swapchains, spaces and frame loop. The functions of a frame answer in the order the specification checks:
// the handle, the structures, a lost session, the session's state, the order of the calls, and then the values. Nothing here allocates
// once the objects exist, so a steady frame allocates nothing.
internal static unsafe partial class Entry
{
    private const int EyeCount = 2;
    private const float MinimumOrientationLengthSquared = 1e-6f;

    // The formats the graphics APIs call their own: Direct3D's are DXGI_FORMAT numbers, Vulkan's are VkFormat numbers.
    private static readonly long[] Direct3DFormats = [29, 91, 28, 87, 40, 55];
    private static readonly long[] VulkanFormats = [43, 50, 37, 44, 126, 124];

    private static readonly ReferenceSpaceType[] SupportedReferenceSpaces = [ReferenceSpaceType.View, ReferenceSpaceType.Local, ReferenceSpaceType.Stage];

    private const SpaceLocationFlags FullyTracked = SpaceLocationFlags.OrientationValid | SpaceLocationFlags.PositionValid
        | SpaceLocationFlags.OrientationTracked | SpaceLocationFlags.PositionTracked;

    private const ViewStateFlags FullyTrackedViews = ViewStateFlags.OrientationValid | ViewStateFlags.PositionValid
        | ViewStateFlags.OrientationTracked | ViewStateFlags.PositionTracked;

    [UnmanagedCallersOnly]
    private static XrResult CreateSwapchain(ulong session, SwapchainCreateInfo* info, ulong* swapchain)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || swapchain == null || info->Type != StructureType.SwapchainCreateInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (Array.IndexOf(FormatsOf(simulatedSession), info->Format) < 0)
            return XrResult.ErrorSwapchainFormatUnsupported;
        if (info->Width == 0 || info->Height == 0 || info->SampleCount == 0 || info->ArraySize == 0 || info->MipCount == 0
            || (info->FaceCount != 1 && info->FaceCount != 6))
            return XrResult.ErrorValidationFailure;

        var runtime = SimulatedRuntime.Current!;
        var desc = new SwapchainDesc
        {
            Usage = info->UsageFlags,
            Format = info->Format,
            SampleCount = info->SampleCount,
            Width = info->Width,
            Height = info->Height,
            FaceCount = info->FaceCount,
            ArraySize = info->ArraySize,
            MipCount = info->MipCount,
        };
        var images = new nint[SimulatedRuntime.ImagesPerSwapchain];
        try
        {
            runtime.Images.Create(simulatedSession.Binding, in desc, images);
        }
        catch
        {
            return XrResult.ErrorRuntimeFailure;
        }

        var simulatedSwapchain = new SimulatedSwapchain(simulatedSession, desc, images);
        simulatedSession.Swapchains.Add(simulatedSwapchain);
        *swapchain = runtime.Handles.Add(simulatedSwapchain);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroySwapchain(ulong swapchain)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
        runtime.RecordDestruction("xrDestroySwapchain");
        var simulatedSwapchain = runtime.Handles.Find<SimulatedSwapchain>(swapchain);
        if (simulatedSwapchain == null)
            return XrResult.ErrorHandleInvalid;
        simulatedSwapchain.Session.Swapchains.Remove(simulatedSwapchain);
        ReleaseSwapchain(runtime, simulatedSwapchain);
        return XrResult.Success;
    }

    private static void ReleaseSwapchain(SimulatedRuntime runtime, SimulatedSwapchain swapchain)
    {
        runtime.Handles.Remove(swapchain);
        try
        {
            runtime.Images.Destroy(swapchain.Session.Binding, swapchain.Images);
        }
        catch
        {
            // The images' owner failing to let go of them is its own business: the runtime's swapchain is gone either way.
        }
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateSwapchainFormats(ulong session, uint capacity, uint* count, long* formats)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;

        var supported = FormatsOf(simulatedSession);
        var result = Reserve(capacity, count, formats, supported.Length);
        if (capacity == 0 || result != XrResult.Success)
            return result;
        supported.CopyTo(new Span<long>(formats, supported.Length));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateSwapchainImages(ulong swapchain, uint capacity, uint* count, SwapchainImageBaseHeader* images)
    {
        var simulatedSwapchain = FindSwapchain(swapchain);
        if (simulatedSwapchain == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSwapchain.Session.Lost)
            return simulatedSwapchain.Session.LossResult;

        var handles = simulatedSwapchain.Images;
        var result = Reserve(capacity, count, images, handles.Length);
        if (capacity == 0 || result != XrResult.Success)
            return result;

        // Each API's image structure is as large as the others', so the items are walked in that API's own type.
        for (var index = 0; index < handles.Length; index++)
        {
            switch (simulatedSwapchain.Session.Binding.Api)
            {
                case GraphicsApi.D3D11:
                    var d3d11 = (SwapchainImageD3D11KHR*)images + index;
                    if (d3d11->Type != StructureType.SwapchainImageD3D11KHR)
                        return XrResult.ErrorValidationFailure;
                    d3d11->Texture = (void*)handles[index];
                    break;
                case GraphicsApi.D3D12:
                    var d3d12 = (SwapchainImageD3D12KHR*)images + index;
                    if (d3d12->Type != StructureType.SwapchainImageD3D12KHR)
                        return XrResult.ErrorValidationFailure;
                    d3d12->Texture = (void*)handles[index];
                    break;
                default:
                    var vulkan = (SwapchainImageVulkan2KHR*)images + index;
                    if (vulkan->Type != StructureType.SwapchainImageVulkan2KHR)
                        return XrResult.ErrorValidationFailure;
                    vulkan->Image = (ulong)handles[index];
                    break;
            }
        }
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult AcquireSwapchainImage(ulong swapchain, SwapchainImageAcquireInfo* info, uint* index)
    {
        var simulatedSwapchain = FindSwapchain(swapchain);
        if (simulatedSwapchain == null)
            return XrResult.ErrorHandleInvalid;
        if (index == null || (info != null && info->Type != StructureType.SwapchainImageAcquireInfo))
            return XrResult.ErrorValidationFailure;
        if (simulatedSwapchain.Session.Lost)
            return simulatedSwapchain.Session.LossResult;
        var result = simulatedSwapchain.Acquire(out var acquired);
        *index = acquired;
        return result;
    }

    // Waiting never blocks: the simulated compositor is done with every image.
    [UnmanagedCallersOnly]
    private static XrResult WaitSwapchainImage(ulong swapchain, SwapchainImageWaitInfo* info)
    {
        var simulatedSwapchain = FindSwapchain(swapchain);
        if (simulatedSwapchain == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.SwapchainImageWaitInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSwapchain.Session.Lost)
            return simulatedSwapchain.Session.LossResult;
        return simulatedSwapchain.Wait();
    }

    [UnmanagedCallersOnly]
    private static XrResult ReleaseSwapchainImage(ulong swapchain, SwapchainImageReleaseInfo* info)
    {
        var simulatedSwapchain = FindSwapchain(swapchain);
        if (simulatedSwapchain == null)
            return XrResult.ErrorHandleInvalid;
        if (info != null && info->Type != StructureType.SwapchainImageReleaseInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSwapchain.Session.Lost)
            return simulatedSwapchain.Session.LossResult;
        return simulatedSwapchain.Release();
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateReferenceSpaces(ulong session, uint capacity, uint* count, ReferenceSpaceType* spaces)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;

        var result = Reserve(capacity, count, spaces, SupportedReferenceSpaces.Length);
        if (capacity == 0 || result != XrResult.Success)
            return result;
        SupportedReferenceSpaces.CopyTo(new Span<ReferenceSpaceType>(spaces, SupportedReferenceSpaces.Length));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult CreateReferenceSpace(ulong session, ReferenceSpaceCreateInfo* info, ulong* space)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || space == null || info->Type != StructureType.ReferenceSpaceCreateInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (Array.IndexOf(SupportedReferenceSpaces, info->ReferenceSpaceType) < 0)
            return XrResult.ErrorReferenceSpaceUnsupported;
        var orientation = info->PoseInReferenceSpace.Orientation;
        if (!(orientation.LengthSquared() > MinimumOrientationLengthSquared) || !float.IsFinite(info->PoseInReferenceSpace.Position.LengthSquared()))
            return XrResult.ErrorPoseInvalid;

        var runtime = SimulatedRuntime.Current!;
        var simulatedSpace = new SimulatedSpace(simulatedSession, info->ReferenceSpaceType,
            new Posef { Orientation = Quaternion.Normalize(orientation), Position = info->PoseInReferenceSpace.Position });
        simulatedSession.Spaces.Add(simulatedSpace);
        *space = runtime.Handles.Add(simulatedSpace);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetReferenceSpaceBoundsRect(ulong session, ReferenceSpaceType type, Extent2Df* bounds)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (bounds == null)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (Array.IndexOf(SupportedReferenceSpaces, type) < 0)
            return XrResult.ErrorReferenceSpaceUnsupported;

        *bounds = default;
        if (type != ReferenceSpaceType.Stage || SimulatedRuntime.Current!.Headset.StageBounds is not { } stage)
            return XrResult.SpaceBoundsUnavailable;
        *bounds = stage;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroySpace(ulong space)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
        runtime.RecordDestruction("xrDestroySpace");
        var simulatedSpace = runtime.Handles.Find<SimulatedSpace>(space);
        if (simulatedSpace == null)
            return XrResult.ErrorHandleInvalid;
        simulatedSpace.Session.Spaces.Remove(simulatedSpace);
        runtime.Handles.Remove(simulatedSpace);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult LocateSpace(ulong space, ulong baseSpace, long time, Native.SpaceLocation* location)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSpace = runtime?.Handles.Find<SimulatedSpace>(space);
        var simulatedBase = runtime?.Handles.Find<SimulatedSpace>(baseSpace);
        if (runtime == null || simulatedSpace == null || simulatedBase == null)
            return XrResult.ErrorHandleInvalid;
        if (location == null || location->Type != StructureType.SpaceLocation)
            return XrResult.ErrorValidationFailure;
        if (simulatedSpace.Session.Lost)
            return simulatedSpace.Session.LossResult;
        if (time <= 0)
            return XrResult.ErrorTimeInvalid;

        var head = runtime.Head;
        if (!simulatedSpace.TryWorldPose(head, out var spacePose) || !simulatedBase.TryWorldPose(head, out var basePose))
        {
            // A space that follows nothing is not located, which is an answer and not a failure.
            location->LocationFlags = SpaceLocationFlags.None;
            location->Pose = Posef.Identity;
            for (var chained = (ChainHeader*)location->Next; chained != null; chained = chained->Next)
                if (chained->Type == StructureType.SpaceVelocity)
                    ((Native.SpaceVelocity*)chained)->VelocityFlags = SpaceVelocityFlags.None;
            return XrResult.Success;
        }
        location->LocationFlags = FullyTracked;
        location->Pose = Poses.Compose(Poses.Invert(basePose), spacePose);
        for (var chained = (ChainHeader*)location->Next; chained != null; chained = chained->Next)
        {
            if (chained->Type != StructureType.SpaceVelocity)
                continue;
            var velocity = (Native.SpaceVelocity*)chained;
            var (linear, angular) = simulatedSpace.WorldVelocity;
            var toBase = Quaternion.Conjugate(basePose.Orientation);
            velocity->VelocityFlags = SpaceVelocityFlags.LinearValid | SpaceVelocityFlags.AngularValid;
            velocity->LinearVelocity = Vector3.Transform(linear, toBase);
            velocity->AngularVelocity = Vector3.Transform(angular, toBase);
        }
        return XrResult.Success;
    }

    // Both frame calls take a pointer to their argument structure that the specification lets be null.
    [UnmanagedCallersOnly]
    private static XrResult WaitFrame(ulong session, FrameWaitInfo* info, Native.FrameState* state)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (state == null || state->Type != StructureType.FrameState || (info != null && info->Type != StructureType.FrameWaitInfo))
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (!simulatedSession.Running)
            return XrResult.ErrorSessionNotRunning;
        // A real runtime blocks a second xrWaitFrame until the frame of the first one is begun, which on one thread is a hang for good.
        // Answering is the simulator's kindness: a program that waits twice has forgotten xrBeginFrame, and finds out in its test.
        if (simulatedSession.Waited)
            return XrResult.ErrorCallOrderInvalid;

        var time = SimulatedRuntime.Current!.AdvanceOneFrame(simulatedSession.RefreshRate, out var period);
        state->PredictedDisplayTime = time;
        state->PredictedDisplayPeriod = period;
        state->ShouldRender = simulatedSession.State is SessionState.Visible or SessionState.Focused ? XrConstants.True : XrConstants.False;
        simulatedSession.Waited = true;
        simulatedSession.WaitedTime = time;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult BeginFrame(ulong session, FrameBeginInfo* info)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info != null && info->Type != StructureType.FrameBeginInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (!simulatedSession.Running)
            return XrResult.ErrorSessionNotRunning;
        if (!simulatedSession.Waited)
            return XrResult.ErrorCallOrderInvalid;

        // A frame that was begun and never ended is dropped, which the runtime says in its answer.
        var result = simulatedSession.Begun ? XrResult.FrameDiscarded : XrResult.Success;
        simulatedSession.Begun = true;
        simulatedSession.BegunTime = simulatedSession.WaitedTime;
        simulatedSession.Waited = false;
        return result;
    }

    [UnmanagedCallersOnly]
    private static XrResult EndFrame(ulong session, FrameEndInfo* info)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
        runtime.EndFrameCalls++;
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.FrameEndInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (!simulatedSession.Running)
            return XrResult.ErrorSessionNotRunning;
        if (!simulatedSession.Begun)
            return XrResult.ErrorCallOrderInvalid;
        if (info->DisplayTime != simulatedSession.BegunTime)
            return XrResult.ErrorTimeInvalid;
        if (info->EnvironmentBlendMode != EnvironmentBlendMode.Opaque)
            return XrResult.ErrorEnvironmentBlendModeUnsupported;
        if (info->LayerCount > MaxLayerCount)
            return XrResult.ErrorLayerLimitExceeded;
        if (info->LayerCount > 0 && info->Layers == null)
            return XrResult.ErrorValidationFailure;

        // Every layer is checked before any is recorded, so a refused frame leaves the last frame as it was.
        for (var index = 0; index < info->LayerCount; index++)
        {
            var result = CheckLayer(simulatedSession, info->Layers[index]);
            if (result != XrResult.Success)
                return result;
        }

        var frame = runtime.LastFrame;
        frame.Number++;
        frame.DisplayTime = info->DisplayTime;
        frame.BlendMode = info->EnvironmentBlendMode;
        frame.LayerCount = (int)info->LayerCount;
        for (var index = 0; index < info->LayerCount; index++)
            RecordLayer(runtime, frame.Layer(index), info->Layers[index]);

        // A layer of the next frame needs an image released in it.
        foreach (var swapchain in simulatedSession.Swapchains)
            swapchain.ReleasedThisFrame = false;
        simulatedSession.Begun = false;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult LocateViews(ulong session, ViewLocateInfo* info, ViewState* state, uint capacity, uint* count, Native.View* views)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSession = FindSession(session);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || state == null || count == null || info->Type != StructureType.ViewLocateInfo || state->Type != StructureType.ViewState)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (info->ViewConfigurationType != ViewConfigurationType.PrimaryStereo)
            return XrResult.ErrorViewConfigurationTypeUnsupported;
        if (info->DisplayTime <= 0)
            return XrResult.ErrorTimeInvalid;
        var space = runtime.Handles.Find<SimulatedSpace>(info->Space);
        if (space == null)
            return XrResult.ErrorHandleInvalid;

        *count = EyeCount;
        if (capacity == 0)
            return XrResult.Success;
        if (capacity < EyeCount)
            return XrResult.ErrorSizeInsufficient;
        if (views == null)
            return XrResult.ErrorValidationFailure;
        for (var eye = 0; eye < EyeCount; eye++)
            if (views[eye].Type != StructureType.View)
                return XrResult.ErrorValidationFailure;

        // Each eye is half the distance between the eyes from the head along the head's own X axis, the left one on the negative side,
        // and looks where the head does.
        var headset = runtime.Headset;
        var head = runtime.Head;
        var fromSpace = Poses.Invert(space.WorldPose(head));
        for (var eye = 0; eye < EyeCount; eye++)
        {
            var side = eye == 0 ? -1f : 1f;
            var eyeInHead = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(side * headset.EyeDistance / 2f, 0f, 0f) };
            views[eye].Pose = Poses.Compose(fromSpace, Poses.Compose(head, eyeInHead));
            views[eye].Fov = eye == 0 ? headset.LeftFov : headset.RightFov;
        }
        state->ViewStateFlags = FullyTrackedViews;
        return XrResult.Success;
    }

    private static long[] FormatsOf(SimulatedSession session) => session.Binding.Api == GraphicsApi.Vulkan ? VulkanFormats : Direct3DFormats;

    private static SimulatedSwapchain? FindSwapchain(ulong handle) => SimulatedRuntime.Current?.Handles.Find<SimulatedSwapchain>(handle);

    // Whether a layer can be shown: it is of a kind the runtime knows, in a space of the session, with the right number of views, each
    // showing an image that was released since the last frame ended.
    private static XrResult CheckLayer(SimulatedSession session, CompositionLayerBaseHeader* layer)
    {
        if (layer == null)
            return XrResult.ErrorLayerInvalid;
        if (layer->Type != StructureType.CompositionLayerProjection && layer->Type != StructureType.CompositionLayerQuad)
            return XrResult.ErrorLayerInvalid;
        var space = SimulatedRuntime.Current!.Handles.Find<SimulatedSpace>(layer->Space);
        if (space == null || space.Session != session)
            return XrResult.ErrorHandleInvalid;

        if (layer->Type == StructureType.CompositionLayerQuad)
        {
            var quad = (CompositionLayerQuad*)layer;
            if (quad->EyeVisibility is < EyeVisibility.Both or > EyeVisibility.Right)
                return XrResult.ErrorValidationFailure;
            return CheckImage(session, &quad->SubImage);
        }

        var projection = (CompositionLayerProjection*)layer;
        if (projection->ViewCount != EyeCount || projection->Views == null)
            return XrResult.ErrorValidationFailure;
        for (var eye = 0; eye < EyeCount; eye++)
        {
            var view = projection->Views + eye;
            if (view->Type != StructureType.CompositionLayerProjectionView)
                return XrResult.ErrorValidationFailure;
            var result = CheckImage(session, &view->SubImage);
            if (result != XrResult.Success)
                return result;
            var depth = FindDepth(view->Next);
            if (depth == null)
                continue;
            if (!session.Instance.Extensions.Contains(XrExtensions.Depth))
                return XrResult.ErrorValidationFailure;
            result = CheckImage(session, &depth->SubImage);
            if (result != XrResult.Success)
                return result;
        }
        return XrResult.Success;
    }

    private static XrResult CheckImage(SimulatedSession session, Native.SwapchainSubImage* image)
    {
        var swapchain = FindSwapchain(image->Swapchain);
        if (swapchain == null || swapchain.Session != session)
            return XrResult.ErrorHandleInvalid;
        if (!swapchain.ReleasedThisFrame)
            return XrResult.ErrorLayerInvalid;

        var rect = image->ImageRect;
        if (rect.Offset.X < 0 || rect.Offset.Y < 0 || rect.Extent.Width <= 0 || rect.Extent.Height <= 0
            || rect.Offset.X + (long)rect.Extent.Width > swapchain.Desc.Width || rect.Offset.Y + (long)rect.Extent.Height > swapchain.Desc.Height)
            return XrResult.ErrorSwapchainRectInvalid;
        return image->ImageArrayIndex < swapchain.Desc.ArraySize ? XrResult.Success : XrResult.ErrorValidationFailure;
    }

    private static CompositionLayerDepthInfoKHR* FindDepth(void* chain)
    {
        for (var link = (ChainHeader*)chain; link != null; link = link->Next)
            if (link->Type == StructureType.CompositionLayerDepthInfoKHR)
                return (CompositionLayerDepthInfoKHR*)link;
        return null;
    }

    private static void RecordLayer(SimulatedRuntime runtime, SimulatedLayer recorded, CompositionLayerBaseHeader* layer)
    {
        recorded.Space = runtime.Handles.Find<SimulatedSpace>(layer->Space)!.Kind;
        recorded.Flags = layer->LayerFlags;

        if (layer->Type == StructureType.CompositionLayerQuad)
        {
            var quad = (CompositionLayerQuad*)layer;
            recorded.Kind = SimulatedLayerKind.Quad;
            recorded.ViewCount = 0;
            recorded.Eyes = quad->EyeVisibility;
            recorded.QuadPose = quad->Pose;
            recorded.QuadSize = new Vector2(quad->Size.Width, quad->Size.Height);
            recorded.QuadImageIndex = FindSwapchain(quad->SubImage.Swapchain)!.LastReleased;
            recorded.QuadRect = quad->SubImage.ImageRect;
            return;
        }

        var projection = (CompositionLayerProjection*)layer;
        recorded.Kind = SimulatedLayerKind.Projection;
        recorded.ViewCount = EyeCount;
        recorded.Eyes = EyeVisibility.Both;
        for (var eye = 0; eye < EyeCount; eye++)
        {
            var view = projection->Views + eye;
            var depth = FindDepth(view->Next);
            recorded.ViewStorage[eye] = new SimulatedView
            {
                Pose = view->Pose,
                Fov = view->Fov,
                ColorImageIndex = FindSwapchain(view->SubImage.Swapchain)!.LastReleased,
                ColorRect = view->SubImage.ImageRect,
                ColorArrayIndex = view->SubImage.ImageArrayIndex,
                DepthPresent = depth != null,
                DepthImageIndex = depth != null ? FindSwapchain(depth->SubImage.Swapchain)!.LastReleased : 0,
                MinDepth = depth != null ? depth->MinDepth : 0f,
                MaxDepth = depth != null ? depth->MaxDepth : 0f,
                NearZ = depth != null ? depth->NearZ : 0f,
                FarZ = depth != null ? depth->FarZ : 0f,
            };
        }
    }
}
