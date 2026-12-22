// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// A session ties a program's graphics device to the headset. Its state follows the events the program reads with
/// <see cref="XrInstance.PollEvent"/>. Disposing a session never throws, even when the session was lost; the instance disposes the sessions
/// that are left when it is disposed itself.
/// </summary>
public sealed unsafe class XrSession : IDisposable
{
    /// <summary>The most action sets <see cref="SyncActions"/> takes at once.</summary>
    public const int MaxActiveActionSets = 32;

    private readonly float[] refreshRates;
    private readonly long[] swapchainFormats;
    private readonly ReferenceSpaceType[] referenceSpaces;
    private readonly List<IDisposable> children = [];
    private float refreshRate;
    private bool disposed;

    internal XrSession(XrSystem system, GraphicsBinding binding, ulong handle)
    {
        System = system;
        Binding = binding;
        Handle = handle;
        refreshRates = system.Instance.Has(XrExtensions.RefreshRate) ? ReadRefreshRates() : [];
        var functions = system.Instance.Functions;
        swapchainFormats = Enumerate.Items<long>("xrEnumerateSwapchainFormats", null,
            (capacity, count, items) => functions.EnumerateSwapchainFormats(handle, capacity, count, items));
        referenceSpaces = Enumerate.Items<ReferenceSpaceType>("xrEnumerateReferenceSpaces", null,
            (capacity, count, items) => functions.EnumerateReferenceSpaces(handle, capacity, count, items));
        Layers = new XrFrameLayers(Math.Max((int)system.MaxLayerCount, 1), system.Instance.Has(XrExtensions.Depth));
    }

    /// <summary>The layers of the frame being built, kept and reused by the session: see <see cref="XrFrameLayers"/>.</summary>
    public XrFrameLayers Layers { get; }

    /// <summary>The pixel formats the runtime makes swapchains in, in the graphics API's own numbers, the one it likes best first.</summary>
    public ReadOnlySpan<long> SwapchainFormats => swapchainFormats;

    /// <summary>The kinds of reference space the runtime has.</summary>
    public ReadOnlySpan<ReferenceSpaceType> ReferenceSpaces => referenceSpaces;

    public XrSystem System { get; }

    public GraphicsBinding Binding { get; }

    /// <summary>The state the last event for this session told. It is <see cref="SessionState.Unknown"/> until the first one is read.</summary>
    public SessionState State { get; private set; }

    /// <summary>Whether <see cref="Begin"/> was accepted and <see cref="End"/> has not been yet.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Whether the runtime has lost the session: it announced the loss or answered a call with <see cref="XrResult.ErrorSessionLost"/>.
    /// Losing the instance (<see cref="XrResult.ErrorInstanceLost"/>) loses its sessions too, and turns this true.
    /// </summary>
    public bool IsLost { get; private set; }

    internal ulong Handle { get; }

    /// <summary>The refresh rates of the display, in hertz. Empty unless the instance enabled <see cref="XrExtensions.RefreshRate"/>.</summary>
    public ReadOnlySpan<float> RefreshRates => refreshRates;

    /// <summary>
    /// The display's refresh rate now, in hertz, or 0 without <see cref="XrExtensions.RefreshRate"/>. A session the runtime cannot answer for
    /// gives the last rate it knew, and a lost one turns <see cref="IsLost"/> true.
    /// </summary>
    public float RefreshRate
    {
        get
        {
            var functions = Functions;
            if (!System.Instance.Has(XrExtensions.RefreshRate))
                return 0f;
            float rate;
            if (Track(functions.GetDisplayRefreshRateFB(Handle, &rate)) >= 0)
                refreshRate = rate;
            return refreshRate;
        }
    }

    /// <summary>Whether the eyes' visibility masks can be read: the instance enabled <see cref="XrExtensions.VisibilityMask"/>, which the runtime offered.</summary>
    public bool HasVisibilityMask => System.Instance.Has(XrExtensions.VisibilityMask);

    internal XrFunctions Functions
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return System.Instance.Functions;
        }
    }

    /// <summary>
    /// Starts the session, which the runtime allows once it has told the program <see cref="SessionState.Ready"/>. Throws
    /// <see cref="XrException"/> with <see cref="XrResult.ErrorSessionNotReady"/> before that.
    /// </summary>
    public void Begin(ViewConfigurationType viewConfiguration = ViewConfigurationType.PrimaryStereo)
    {
        var info = new SessionBeginInfo { Type = StructureType.SessionBeginInfo, PrimaryViewConfigurationType = viewConfiguration };
        Check(Functions.BeginSession(Handle, &info), "xrBeginSession");
        IsRunning = true;
    }

    /// <summary>Ends the session, which the runtime allows after it has told the program <see cref="SessionState.Stopping"/>.</summary>
    public void End()
    {
        Check(Functions.EndSession(Handle), "xrEndSession");
        IsRunning = false;
    }

    /// <summary>Asks the runtime to stop the session and then to tell the program <see cref="SessionState.Exiting"/>.</summary>
    public void RequestExit() => Check(Functions.RequestExitSession(Handle), "xrRequestExitSession");

    /// <summary>
    /// Asks for a refresh rate, which must be one of <see cref="RefreshRates"/> or 0 for the runtime's own choice. The runtime tells the
    /// program with an event when the rate changes. Throws <see cref="InvalidOperationException"/> unless the instance enabled
    /// <see cref="XrExtensions.RefreshRate"/>.
    /// </summary>
    public void RequestRefreshRate(float rate)
    {
        var functions = Functions;
        if (!System.Instance.Has(XrExtensions.RefreshRate))
            throw new InvalidOperationException($"The instance was made without {XrExtensions.RefreshRate}, which this needs: ask for it in InstanceOptions.Extensions.");
        Check(functions.RequestDisplayRefreshRateFB(Handle, rate), "xrRequestDisplayRefreshRateFB");
    }

    /// <summary>
    /// Makes a swapchain. A face count, array size, mip count or sample count of 0 in <paramref name="desc"/> means 1. Throws
    /// <see cref="XrException"/> when the runtime refuses, for example for a format that is not in <see cref="SwapchainFormats"/>.
    /// </summary>
    public XrSwapchain CreateSwapchain(in SwapchainDesc desc)
    {
        var functions = Functions;
        var made = desc;
        made.SampleCount = Math.Max(made.SampleCount, 1);
        made.FaceCount = Math.Max(made.FaceCount, 1);
        made.ArraySize = Math.Max(made.ArraySize, 1);
        made.MipCount = Math.Max(made.MipCount, 1);
        var info = new SwapchainCreateInfo
        {
            Type = StructureType.SwapchainCreateInfo,
            UsageFlags = made.Usage,
            Format = made.Format,
            SampleCount = made.SampleCount,
            Width = made.Width,
            Height = made.Height,
            FaceCount = made.FaceCount,
            ArraySize = made.ArraySize,
            MipCount = made.MipCount,
        };
        ulong handle;
        Check(functions.CreateSwapchain(Handle, &info, &handle), "xrCreateSwapchain");
        try
        {
            var swapchain = new XrSwapchain(this, handle, made, ReadImages(handle));
            Adopt(swapchain);
            return swapchain;
        }
        catch
        {
            functions.DestroySwapchain(handle);
            throw;
        }
    }

    /// <summary>Makes a reference space whose origin is <paramref name="poseInSpace"/> in the runtime's own space of that kind.</summary>
    public XrSpace CreateReferenceSpace(ReferenceSpaceType type, Posef poseInSpace)
    {
        var functions = Functions;
        var info = new ReferenceSpaceCreateInfo { Type = StructureType.ReferenceSpaceCreateInfo, ReferenceSpaceType = type, PoseInReferenceSpace = poseInSpace };
        ulong handle;
        Check(functions.CreateReferenceSpace(Handle, &info, &handle), "xrCreateReferenceSpace");
        var space = new XrSpace(this, handle, type);
        Adopt(space);
        return space;
    }

    /// <summary>
    /// Gives the session the action sets it can read and drive, and fixes their bindings: the runtime picks the controllers' bindings
    /// from the suggestions it has by now, and tells the program with an <see cref="XrEventKind.InteractionProfileChanged"/> event. It can
    /// be done once. Throws <see cref="XrException"/> with <see cref="XrResult.ErrorActionsetsAlreadyAttached"/> the second time.
    /// </summary>
    public void AttachActionSets(ReadOnlySpan<XrActionSet> sets)
    {
        var functions = Functions;
        var handles = new ulong[sets.Length];
        for (var index = 0; index < sets.Length; index++)
            handles[index] = HandleOf(sets[index]);
        fixed (ulong* pointer = handles)
        {
            var info = new SessionActionSetsAttachInfo { Type = StructureType.SessionActionSetsAttachInfo, CountActionSets = (uint)handles.Length, ActionSets = pointer };
            Check(functions.AttachSessionActionSets(Handle, &info), "xrAttachSessionActionSets");
        }
    }

    /// <summary>
    /// Reads the inputs of the sets given, for all hands, which the actions' states then show until the next sync. Call it once a frame.
    /// Answers <see cref="XrResult.SessionNotFocused"/> while the session has no focus, and every state then reads inactive, and
    /// <see cref="XrResult.ErrorActionsetNotAttached"/> for a set the session does not have. No more than
    /// <see cref="MaxActiveActionSets"/> sets can be synced at once.
    /// </summary>
    public XrResult SyncActions(ReadOnlySpan<XrActionSet> active)
    {
        var functions = Functions;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(active.Length, MaxActiveActionSets);
        var native = stackalloc ActiveActionSet[MaxActiveActionSets];
        for (var index = 0; index < active.Length; index++)
            native[index] = new ActiveActionSet { ActionSet = HandleOf(active[index]), SubactionPath = XrConstants.NullPath };
        var info = new ActionsSyncInfo { Type = StructureType.ActionsSyncInfo, CountActiveActionSets = (uint)active.Length, ActiveActionSets = native };
        return Track(functions.SyncActions(Handle, &info));
    }

    /// <summary>
    /// Makes a space that follows a pose action, such as the grip of a hand: <paramref name="poseInAction"/> is where the new space's
    /// origin is in the action's own. <paramref name="subactionPath"/> picks a hand the action was made with, or
    /// <see cref="XrConstants.NullPath"/> for any. The action's set must be attached. Throws <see cref="XrException"/> when the runtime
    /// refuses, for an action that is not a pose action, for example.
    /// </summary>
    public XrSpace CreateActionSpace(XrAction action, ulong subactionPath, Posef poseInAction)
    {
        var functions = Functions;
        ArgumentNullException.ThrowIfNull(action);
        if (action.Set.Instance != System.Instance)
            throw new ArgumentException("The action belongs to another instance than the session does.", nameof(action));
        var info = new ActionSpaceCreateInfo { Type = StructureType.ActionSpaceCreateInfo, Action = action.LiveHandle, SubactionPath = subactionPath, PoseInActionSpace = poseInAction };
        ulong handle;
        Check(functions.CreateActionSpace(Handle, &info, &handle), "xrCreateActionSpace");
        var space = new XrSpace(this, handle, null);
        Adopt(space);
        return space;
    }

    /// <summary>
    /// Makes a tracker of one bare hand's joints. False where hands cannot be tracked: the instance has no
    /// <see cref="XrExtensions.HandTracking"/>, or the headset or the user's settings do not allow it.
    /// </summary>
    public bool TryCreateHandTracker(bool left, [NotNullWhen(true)] out XrHandTracker? tracker)
    {
        tracker = null;
        var functions = Functions;
        if (!System.Instance.Has(XrExtensions.HandTracking))
            return false;
        var info = new HandTrackerCreateInfoEXT { Type = StructureType.HandTrackerCreateInfoEXT, Hand = left ? HandEXT.Left : HandEXT.Right };
        ulong handle;
        if (Track(functions.CreateHandTrackerEXT(Handle, &info, &handle)) < 0)
            return false;
        tracker = new XrHandTracker(this, handle);
        Adopt(tracker);
        return true;
    }

    /// <summary>
    /// The path of the interaction profile the runtime chose for a hand, such as the one of <see cref="XrPaths.RightHand"/>, or
    /// <see cref="XrConstants.NullPath"/> while there is none: before the action sets are attached, or when no suggestion fits the
    /// controller. The program is told when this changes. Before <see cref="AttachActionSets"/> the runtime answers
    /// <see cref="XrResult.ErrorActionsetNotAttached"/>, which this turns into <see cref="XrConstants.NullPath"/>: no profile yet, not a
    /// failure. Any other failure throws <see cref="XrException"/>, a lost session's included: unlike the calls of a frame this one is
    /// for setting up and for reacting to <see cref="XrEventKind.InteractionProfileChanged"/>, so check <see cref="IsLost"/> first.
    /// </summary>
    public ulong CurrentInteractionProfile(ulong topLevelPath)
    {
        var functions = Functions;
        var state = new InteractionProfileState { Type = StructureType.InteractionProfileState };
        var result = Track(functions.GetCurrentInteractionProfile(Handle, topLevelPath, &state));
        if (result == XrResult.ErrorActionsetNotAttached)
            return XrConstants.NullPath;
        XrException.ThrowIfFailed(result, "xrGetCurrentInteractionProfile");
        return state.InteractionProfile;
    }

    /// <summary>The size of the play area, when the runtime has a stage and knows its bounds.</summary>
    public bool TryGetStageBounds(out Vector2 size)
    {
        var functions = Functions;
        var bounds = new Extent2Df();
        var result = functions.GetReferenceSpaceBoundsRect(Handle, ReferenceSpaceType.Stage, &bounds);
        size = default;
        if (result == XrResult.Success)
        {
            size = new Vector2(bounds.Width, bounds.Height);
            return true;
        }
        if (result == XrResult.SpaceBoundsUnavailable || result == XrResult.ErrorReferenceSpaceUnsupported)
            return false;
        Check(result, "xrGetReferenceSpaceBoundsRect");
        return false;
    }

    /// <summary>
    /// Waits until the runtime wants the next frame, and says when it will be shown. The frame calls of this session, this one to
    /// <see cref="LocateViews"/>, answer an <see cref="XrResult"/> and never throw for the runtime's answers: a lost session answers
    /// <see cref="XrResult.ErrorSessionLost"/>, a lost instance <see cref="XrResult.ErrorInstanceLost"/>, and either turns <see cref="IsLost"/>
    /// true. Every frame goes round <see cref="WaitFrame"/>, <see cref="BeginFrame"/> and <see cref="EndFrame"/>, also when
    /// <see cref="FrameState.ShouldRender"/> is false and there is nothing to draw: the frame is then ended with no layers. A real runtime
    /// blocks the second wait until the first frame is begun, so a program that waits twice without beginning hangs; the simulated one
    /// answers <see cref="XrResult.ErrorCallOrderInvalid"/> instead.
    /// </summary>
    public XrResult WaitFrame(out FrameState state)
    {
        var functions = Functions;
        var info = new FrameWaitInfo { Type = StructureType.FrameWaitInfo };
        var native = new Native.FrameState { Type = StructureType.FrameState };
        var result = Track(functions.WaitFrame(Handle, &info, &native));
        state = result < 0
            ? default
            : new FrameState
            {
                PredictedDisplayTime = native.PredictedDisplayTime,
                PredictedDisplayPeriod = native.PredictedDisplayPeriod,
                ShouldRender = native.ShouldRender != XrConstants.False,
            };
        return result;
    }

    /// <summary>Starts the frame <see cref="WaitFrame"/> announced. The runtime answers <see cref="XrResult.FrameDiscarded"/> when the previous frame was never ended.</summary>
    public XrResult BeginFrame()
    {
        var functions = Functions;
        var info = new FrameBeginInfo { Type = StructureType.FrameBeginInfo };
        return Track(functions.BeginFrame(Handle, &info));
    }

    /// <summary>
    /// Shows <see cref="Layers"/>. The display time is the one <see cref="WaitFrame"/> predicted for the frame. A layer that names a
    /// swapchain or space that was disposed since the layer was added makes this answer <see cref="XrResult.ErrorHandleInvalid"/>
    /// without calling the runtime; <see cref="XrFrameLayers.Clear"/> and add the layers again.
    /// </summary>
    public XrResult EndFrame(long displayTime, EnvironmentBlendMode blendMode)
    {
        var functions = Functions;
        // A layer that names a swapchain or space disposed since it was added is not shown: the runtime is not asked about a dead handle.
        if (Layers.NamesADisposedObject())
            return XrResult.ErrorHandleInvalid;
        var info = new FrameEndInfo
        {
            Type = StructureType.FrameEndInfo,
            DisplayTime = displayTime,
            EnvironmentBlendMode = blendMode,
            LayerCount = (uint)Layers.Count,
            Layers = Layers.Pointers,
        };
        return Track(functions.EndFrame(Handle, &info));
    }

    /// <summary>
    /// Locates the eyes in <paramref name="space"/> at <paramref name="displayTime"/>: one entry of <paramref name="views"/> for each eye
    /// of the primary stereo configuration. A span of more than four entries is treated as one of four.
    /// </summary>
    public XrResult LocateViews(long displayTime, XrSpace space, Span<View> views, out ViewStateFlags flags)
    {
        var functions = Functions;
        ArgumentNullException.ThrowIfNull(space);
        // A longer span is a capacity the runtime may use no more of than it has eyes: only the start of it is filled.
        var capacity = Math.Min(views.Length, XrFrameLayers.MaxViewsPerProjection);
        var info = new ViewLocateInfo
        {
            Type = StructureType.ViewLocateInfo,
            ViewConfigurationType = ViewConfigurationType.PrimaryStereo,
            DisplayTime = displayTime,
            Space = space.LiveHandle,
        };
        var state = new ViewState { Type = StructureType.ViewState };
        var native = stackalloc Native.View[XrFrameLayers.MaxViewsPerProjection];
        for (var index = 0; index < capacity; index++)
            native[index] = new Native.View { Type = StructureType.View };

        uint count;
        var result = Track(functions.LocateViews(Handle, &info, &state, (uint)capacity, &count, native));
        flags = ViewStateFlags.None;
        if (result < 0)
            return result;
        flags = state.ViewStateFlags;
        for (var index = 0; index < Math.Min(count, (uint)capacity); index++)
            views[index] = new View { Pose = native[index].Pose, Fov = native[index].Fov };
        return result;
    }

    /// <summary>
    /// Reads one eye's visibility mask of the primary stereo configuration into <paramref name="mask"/>, which keeps its arrays from one
    /// read to the next, so a mask that needs no more room than before allocates nothing. Read it once the session is made and again at
    /// each <see cref="XrEventKind.VisibilityMaskChanged"/> event. A runtime that has no mask for the eye gives an empty one. Like the calls
    /// of a frame it answers an <see cref="XrResult"/> and never throws for the runtime's answers, a lost session's included, and the mask
    /// is empty after a failure. Throws <see cref="InvalidOperationException"/> without <see cref="HasVisibilityMask"/>, and
    /// <see cref="ArgumentOutOfRangeException"/> for an eye that <see cref="XrSystem.Views"/> does not have.
    /// </summary>
    public XrResult GetVisibilityMask(int viewIndex, VisibilityMaskType type, VisibilityMask mask)
    {
        ArgumentNullException.ThrowIfNull(mask);
        mask.Clear(viewIndex, type);
        var result = GetVisibilityMask(viewIndex, type, [], [], out var vertexCount, out var indexCount);
        if (result < 0 || (vertexCount == 0 && indexCount == 0))
            return result;
        for (var attempt = 0; ; attempt++)
        {
            mask.Reserve(vertexCount, indexCount);
            result = GetVisibilityMask(viewIndex, type, mask.VertexRoom, mask.IndexRoom, out vertexCount, out indexCount);
            // A mask that grew between the count and the fill is answered with the new counts, and filled once more.
            if (result != XrResult.ErrorSizeInsufficient || attempt > 0)
                break;
        }
        if (result >= 0)
            mask.Fill(vertexCount, indexCount);
        return result;
    }

    /// <summary>
    /// Reads one eye's visibility mask into the program's own arrays, through the runtime's two-call idiom: empty spans ask only for the
    /// counts, and spans too short for the mask are answered with <see cref="XrResult.ErrorSizeInsufficient"/>. Both answers, and success,
    /// give the counts of the mask's vertices and indices; on success the start of each span holds them. The rest is as for
    /// <see cref="GetVisibilityMask(int, VisibilityMaskType, VisibilityMask)"/>.
    /// </summary>
    public XrResult GetVisibilityMask(int viewIndex, VisibilityMaskType type, Span<Vector2> vertices, Span<uint> indices, out int vertexCount, out int indexCount)
    {
        var functions = Functions;
        if (!HasVisibilityMask)
            throw new InvalidOperationException($"The instance was made without {XrExtensions.VisibilityMask}, which this needs: ask for it in InstanceOptions.Extensions.");
        ArgumentOutOfRangeException.ThrowIfNegative(viewIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(viewIndex, System.Views.Length);
        var native = new VisibilityMaskKHR { Type = StructureType.VisibilityMaskKHR, VertexCapacityInput = (uint)vertices.Length, IndexCapacityInput = (uint)indices.Length };
        XrResult result;
        fixed (Vector2* vertexStart = vertices)
        fixed (uint* indexStart = indices)
        {
            native.Vertices = vertexStart;
            native.Indices = indexStart;
            result = Track(functions.GetVisibilityMaskKHR(Handle, ViewConfigurationType.PrimaryStereo, (uint)viewIndex, type, &native));
        }
        // The counts come with a success and with a capacity too small; any other answer leaves them unknown.
        var counted = result >= 0 || result == XrResult.ErrorSizeInsufficient;
        vertexCount = counted ? (int)native.VertexCountOutput : 0;
        indexCount = counted ? (int)native.IndexCountOutput : 0;
        return result;
    }

    /// <summary>
    /// Destroys the session, the swapchains and spaces made from it first. Whatever the runtime answers, the session is gone afterwards;
    /// disposing again does nothing.
    /// </summary>
    public void Dispose()
    {
        if (disposed)
            return;
        var functions = Functions;
        while (children.Count > 0)
        {
            var child = children[^1];
            children.RemoveAt(children.Count - 1);
            child.Dispose();
        }
        disposed = true;
        functions.DestroySession(Handle);
        Layers.Free();
        System.Instance.Release(this);
    }

    internal void Update(SessionState state)
    {
        State = state;
        if (state == SessionState.LossPending)
            MarkLost();
    }

    /// <summary>Makes the session a lost one: it cannot run any more, and the runtime answers its calls with <see cref="XrResult.ErrorSessionLost"/>.</summary>
    private void MarkLost()
    {
        IsLost = true;
        IsRunning = false;
    }

    /// <summary>Notes what a call answered, a loss included, and gives the answer back.</summary>
    internal XrResult Track(XrResult result)
    {
        if (result == XrResult.ErrorSessionLost || result == XrResult.SessionLossPending)
            MarkLost();
        else if (result == XrResult.ErrorInstanceLost)
        {
            MarkLost();
            System.Instance.Track(result);
        }
        return result;
    }

    /// <summary>Makes the session responsible for disposing <paramref name="child"/> before itself.</summary>
    internal void Adopt(IDisposable child) => children.Add(child);

    /// <summary>Lets go of a child that was disposed on its own.</summary>
    internal void Release(IDisposable child) => children.Remove(child);

    private ulong HandleOf(XrActionSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (set.Instance != System.Instance)
            throw new ArgumentException($"The action set \"{set.Name}\" belongs to another instance than the session does.", nameof(set));
        return set.LiveHandle;
    }

    private void Check(XrResult result, string call)
    {
        Track(result);
        XrException.ThrowIfFailed(result, call);
    }

    private nint[] ReadImages(ulong swapchain)
    {
        var functions = System.Instance.Functions;
        return Binding.Api switch
        {
            GraphicsApi.D3D11 => ReadImages<SwapchainImageD3D11KHR>(functions, swapchain, StructureType.SwapchainImageD3D11KHR, image => (nint)image.Texture),
            GraphicsApi.D3D12 => ReadImages<SwapchainImageD3D12KHR>(functions, swapchain, StructureType.SwapchainImageD3D12KHR, image => (nint)image.Texture),
            _ => ReadImages<SwapchainImageVulkan2KHR>(functions, swapchain, StructureType.SwapchainImageVulkan2KHR, image => (nint)image.Image),
        };
    }

    private static nint[] ReadImages<T>(XrFunctions functions, ulong swapchain, StructureType type, Func<T, nint> handle) where T : unmanaged
    {
        var images = Enumerate.Items<T>("xrEnumerateSwapchainImages", type,
            (capacity, count, items) => functions.EnumerateSwapchainImages(swapchain, capacity, count, (SwapchainImageBaseHeader*)items));
        return Array.ConvertAll(images, image => handle(image));
    }

    private float[] ReadRefreshRates()
    {
        var functions = System.Instance.Functions;
        var session = Handle;
        return Enumerate.Items<float>("xrEnumerateDisplayRefreshRatesFB", null, (capacity, count, items) => functions.EnumerateDisplayRefreshRatesFB(session, capacity, count, items));
    }
}
