// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>
/// An OpenXR runtime written in C#, for tests that have no headset. Its <c>xrGetInstanceProcAddr</c> hands out
/// <c>[UnmanagedCallersOnly]</c> functions, so a program under test goes through the code path a real runtime takes. Its entry points are
/// static, so one simulated runtime lives at a time: they find it through <see cref="Current"/>.
/// </summary>
public sealed unsafe class SimulatedRuntime : IDisposable
{
    internal const string RuntimeName = "Fluxion Simulated Runtime";
    internal const ulong RuntimeVersion = 0x0001_0000_0000_0000;

    /// <summary>The system id the simulated headset has in every instance.</summary>
    internal const ulong SystemId = 1;

    /// <summary>How many eyes the headset has, which is how many views its primary stereo configuration has.</summary>
    internal const int EyeCount = 2;

    /// <summary>How many images each swapchain has.</summary>
    public const int ImagesPerSwapchain = 3;

    /// <summary>Where the scripted head starts: standing, at this height in metres.</summary>
    private const float StandingEyeHeight = 1.6f;

    /// <summary>The refresh rate frames last by when the headset names none, in hertz.</summary>
    private const float FallbackRefreshRate = 60f;

    private const double NanosecondsPerSecond = 1e9;

    /// <summary>Where a hand starts: at this height in metres, this far to its side and this far in front of the head.</summary>
    private const float HandHeight = 1.2f;
    private const float HandSideOffset = 0.2f;
    private const float HandForwardOffset = -0.3f;

    private static SimulatedRuntime? current;

    private readonly object extensionsLock = new();
    private string? extensionToAddAfterCount;
    private readonly List<string> destroyed = [];
    private long time;
    private readonly Dictionary<string, SimulatedInput> inputs = [];
    private readonly Posef[] grips = new Posef[2];
    private readonly Posef[] aims = new Posef[2];
    private readonly bool[] controllerHeld = [true, true];
    private readonly (Vector3 Linear, Vector3 Angular)[] velocities = new (Vector3, Vector3)[2];
    private readonly HandJointPlace[]?[] joints = new HandJointPlace[]?[2];
    private readonly (long Duration, float Frequency, float Amplitude)?[] haptics = new (long, float, float)?[2];
    private readonly SimulatedVisibilityMask[] visibilityMasks;

    /// <summary>Makes the simulated runtime. Throws <see cref="InvalidOperationException"/> while another one lives.</summary>
    public SimulatedRuntime(SimulatedHeadset headset) : this(headset, new PlaceholderImages())
    {
    }

    /// <summary>Makes the simulated runtime with swapchain images from <paramref name="images"/>.</summary>
    public SimulatedRuntime(SimulatedHeadset headset, ISimulatedImages images)
    {
        ArgumentNullException.ThrowIfNull(headset);
        ArgumentNullException.ThrowIfNull(images);
        Headset = headset;
        Images = images;
        for (var hand = 0; hand < 2; hand++)
        {
            var side = hand == 0 ? -HandSideOffset : HandSideOffset;
            grips[hand] = aims[hand] = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(side, HandHeight, HandForwardOffset) };
        }
        visibilityMasks = [headset.LeftMask ?? SimulatedVisibilityMask.Ellipse(headset.LeftFov), headset.RightMask ?? SimulatedVisibilityMask.Ellipse(headset.RightFov)];
        Extensions = [XrExtensions.D3D11, XrExtensions.D3D12, XrExtensions.Vulkan2, XrExtensions.Depth, XrExtensions.RefreshRate, XrExtensions.TouchPlus,
                      XrExtensions.VisibilityMask, XrExtensions.HandTracking];
        if (Interlocked.CompareExchange(ref current, this, null) != null)
            throw new InvalidOperationException("A simulated runtime already exists: dispose it before making another.");
        Runtime = XrRuntime.FromGetInstanceProcAddr((nint)(delegate* unmanaged<ulong, byte*, nint*, XrResult>)&Entry.GetInstanceProcAddr,
                                                    RuntimeName, XrVersion.Make(1, 0, 34));
    }

    internal static SimulatedRuntime? Current => Volatile.Read(ref current);

    /// <summary>The runtime as a program under test loads it.</summary>
    public XrRuntime Runtime { get; }

    public SimulatedHeadset Headset { get; }

    /// <summary>Where the swapchains' images come from.</summary>
    public ISimulatedImages Images { get; }

    /// <summary>The runtime's clock, in nanoseconds: it starts at zero and moves forward with every frame waited for and every event told.</summary>
    public long Time => Volatile.Read(ref time);

    /// <summary>
    /// Where the head is in the room, in the local and the stage space. The test moves it; the next time the eyes are located they sit
    /// where this puts them.
    /// </summary>
    public Posef Head { get; set; } = new() { Orientation = Quaternion.Identity, Position = new Vector3(0f, StandingEyeHeight, 0f) };

    /// <summary>How many times <c>xrEndFrame</c> reached the runtime, accepted or not: a program that checks its layers first does not add to it.</summary>
    public int EndFrameCalls { get; internal set; }

    /// <summary>What the last <c>xrEndFrame</c> showed. The same object is kept up to date: read it before the next frame ends.</summary>
    public SimulatedFrame LastFrame { get; } = new();

    /// <summary>How many times <c>xrCreateActionSet</c> and <c>xrCreateAction</c> reached the runtime, whatever they answered.</summary>
    public int ActionCreateCalls { get; internal set; }

    /// <summary>
    /// Puts a hand where the test wants it in the room: the grip pose is where the controller is held, the aim pose where it points. The
    /// action spaces bound to the hand's grip and aim paths are located there the next time they are asked for.
    /// </summary>
    public void SetHand(bool left, Posef grip, Posef aim)
    {
        grips[HandIndex(left)] = grip;
        aims[HandIndex(left)] = aim;
    }

    /// <summary>Whether a hand holds its controller, as both do to begin with. One put down is not tracked, and its input is not active.</summary>
    public void SetControllerHeld(bool left, bool held) => controllerHeld[HandIndex(left)] = held;

    internal bool ControllerHeld(int hand) => hand < 0 || controllerHeld[hand];

    /// <summary>
    /// How fast a hand moves in the room, in metres a second, and turns, in radians a second about each of the room's axes: what the hand's
    /// action spaces answer until it is set again. It does not move the hand, which <see cref="SetHand"/> does.
    /// </summary>
    public void SetHandVelocity(bool left, Vector3 linear, Vector3 angular) => velocities[HandIndex(left)] = (linear, angular);

    /// <summary>
    /// Shows the headset a bare hand, whose joints are where the test says in the room, indexed by <see cref="HandJoint"/>; null for a hand
    /// out of its sight, which every hand is to begin with.
    /// </summary>
    public void SetHandJoints(bool left, HandJointPlace[]? places)
    {
        if (places != null)
            ArgumentOutOfRangeException.ThrowIfNotEqual(places.Length, XrHandTracker.JointCount, nameof(places));
        joints[HandIndex(left)] = places;
    }

    /// <summary>Whether the user lets programs track bare hands. While not, making a tracker answers <see cref="XrResult.ErrorFeatureUnsupported"/>.</summary>
    public bool HandTrackingAllowed { get; set; } = true;

    /// <summary>Sets what a button or other boolean input of the controllers reads, such as <c>/user/hand/left/input/x/click</c>.</summary>
    public void SetInput(string path, bool value) => InputAt(path).Set(value);

    /// <summary>Sets what a trigger or other float input reads, such as <c>/user/hand/right/input/trigger/value</c>.</summary>
    public void SetInput(string path, float value) => InputAt(path).Set(value);

    /// <summary>Sets what a thumbstick or other two-axis input reads, such as <c>/user/hand/left/input/thumbstick</c>.</summary>
    public void SetInput(string path, Vector2 value) => InputAt(path).Set(value);

    /// <summary>
    /// The buzz the runtime last was asked to make on a hand, with its duration in nanoseconds, frequency in hertz and amplitude; null
    /// when none was asked for or it was stopped since.
    /// </summary>
    public (long Duration, float Frequency, float Amplitude)? LastHaptic(bool left) => haptics[HandIndex(left)];

    /// <summary>The visibility mask the runtime gives for an eye now, 0 the left and 1 the right: the headset's until it is changed.</summary>
    public SimulatedVisibilityMask VisibilityMask(int viewIndex) => visibilityMasks[viewIndex];

    /// <summary>
    /// Changes an eye's visibility mask, 0 the left and 1 the right, as a runtime does when the lenses are moved: from now on the runtime
    /// gives the new one, and tells each session whose instance enabled <see cref="XrExtensions.VisibilityMask"/> with an event.
    /// </summary>
    public void SetVisibilityMask(int viewIndex, SimulatedVisibilityMask mask)
    {
        ArgumentNullException.ThrowIfNull(mask);
        ArgumentOutOfRangeException.ThrowIfNegative(viewIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(viewIndex, EyeCount);
        visibilityMasks[viewIndex] = mask;
        foreach (var session in Handles.All<SimulatedSession>())
            if (!session.Lost && session.Instance.Extensions.Contains(XrExtensions.VisibilityMask))
                session.Instance.Post(SimulatedEvent.VisibilityMaskChanged(session.Handle, (uint)viewIndex));
    }

    /// <summary>Whether a headset is connected. While it is not, <c>xrGetSystem</c> answers <see cref="XrResult.ErrorFormFactorUnavailable"/>.</summary>
    public bool HeadsetConnected { get; set; } = true;

    /// <summary>The extensions the runtime offers: all of <see cref="XrExtensions"/> to begin with.</summary>
    public List<string> Extensions { get; }

    internal HandleTable Handles { get; } = new();

    internal Posef Grip(int hand) => grips[hand];

    internal Posef Aim(int hand) => aims[hand];

    internal (Vector3 Linear, Vector3 Angular) Velocity(int hand) => velocities[hand];

    internal HandJointPlace[]? Joints(int hand) => joints[hand];

    internal void SetHaptic(int hand, (long Duration, float Frequency, float Amplitude)? haptic) => haptics[hand] = haptic;

    /// <summary>The input of a path, made on first use so that a binding made before the test sets it reads it afterwards.</summary>
    internal SimulatedInput InputAt(string path)
    {
        lock (inputs)
        {
            if (inputs.TryGetValue(path, out var input))
                return input;
            // Only a path that is new is checked, which keeps the calls that move an input from allocating.
            if (!XrPaths.IsValid(path, out var rule))
                throw new ArgumentException($"\"{path}\" is not an OpenXR path: {rule}", nameof(path));
            return inputs[path] = new SimulatedInput();
        }
    }

    private static int HandIndex(bool left) => left ? 0 : 1;

    /// <summary>How many instances are alive: made and not yet destroyed.</summary>
    public int LiveInstanceCount => Handles.All<SimulatedInstance>().Count();

    /// <summary>How many sessions are alive: made and not yet destroyed.</summary>
    public int LiveSessionCount => Handles.All<SimulatedSession>().Count();

    /// <summary>The destroy functions the runtime has been called with, in order, such as <c>xrDestroySession</c>.</summary>
    public IReadOnlyList<string> Destroyed
    {
        get
        {
            lock (destroyed)
                return [.. destroyed];
        }
    }

    /// <summary>Makes <c>xrDestroySession</c> answer an error and keep the session, as a runtime does that cannot let go of one.</summary>
    public bool FailSessionDestruction { get; set; }

    internal HashSet<string> WithheldFunctions { get; } = [];

    /// <summary>Makes <c>xrGetInstanceProcAddr</c> refuse the function, as a runtime does that offers an extension without implementing all of it.</summary>
    public void WithholdFunction(string name) => WithheldFunctions.Add(name);

    /// <summary>
    /// Makes the runtime offer one more extension in the moment between the next two calls of an enumeration, the way a runtime whose
    /// service starts a feature does; the first count then comes up one short.
    /// </summary>
    public void AddExtensionAfterNextCount(string extension)
    {
        lock (extensionsLock)
            extensionToAddAfterCount = extension;
    }

    /// <summary>Tells every instance that events were dropped, as a runtime does when the application polls too slowly.</summary>
    public void QueueEventsLost(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        Post(SimulatedEvent.EventsLost((uint)count));
    }

    /// <summary>Tells the running sessions they became visible: the headset is on, the application shows in it but is not in front.</summary>
    public void Show() => Move(SessionState.Visible);

    /// <summary>Tells the running sessions they have the input focus.</summary>
    public void Focus() => Move(SessionState.Focused);

    /// <summary>Tells the running sessions they lost the input focus but can still be seen.</summary>
    public void Unfocus() => Move(SessionState.Visible);

    /// <summary>Tells the running sessions they cannot be seen, for example while the headset is off the head.</summary>
    public void Hide() => Move(SessionState.Synchronized);

    /// <summary>Tells the running sessions to stop; each ends when its program calls <c>End</c>.</summary>
    public void Stop() => Move(SessionState.Stopping);

    /// <summary>Loses every session: each is told <see cref="SessionState.LossPending"/>, and every call on it answers <see cref="XrResult.ErrorSessionLost"/> from now on.</summary>
    public void Lose()
    {
        foreach (var session in Handles.All<SimulatedSession>())
        {
            session.Lost = true;
            session.Tell(SessionState.LossPending);
        }
    }

    /// <summary>
    /// Loses every instance, as a runtime does when its service stops: each is told <see cref="XrEventKind.InstanceLossPending"/>, and from
    /// then on, at once, every call on it, its sessions, swapchains, spaces and actions answers <see cref="XrResult.ErrorInstanceLost"/>.
    /// Destroying things still works, and <c>xrPollEvent</c> hands out the events that are waiting, the loss-pending one first or among
    /// them, before it answers <see cref="XrResult.ErrorInstanceLost"/> too.
    /// </summary>
    public void LoseInstance()
    {
        Post(SimulatedEvent.InstanceLossPending(NextTime()));
        foreach (var instance in Handles.All<SimulatedInstance>())
            instance.Lost = true;
    }

    /// <summary>Adds the event to the queue of every instance.</summary>
    internal void Post(SimulatedEvent simulatedEvent)
    {
        foreach (var instance in Handles.All<SimulatedInstance>())
            instance.Post(simulatedEvent);
    }

    /// <summary>A moment later than any the runtime has given: its events carry them, so that they come in order.</summary>
    internal long NextTime() => Interlocked.Add(ref time, 1_000_000);

    /// <summary>Moves the clock by one display period at the given refresh rate, and gives the new time and the period.</summary>
    internal long AdvanceOneFrame(float refreshRate, out long period)
    {
        period = (long)(NanosecondsPerSecond / (refreshRate > 0f ? refreshRate : FallbackRefreshRate));
        return Interlocked.Add(ref time, period);
    }

    internal void RecordDestruction(string function)
    {
        lock (destroyed)
            destroyed.Add(function);
    }

    private void Move(SessionState state)
    {
        foreach (var session in Handles.All<SimulatedSession>())
            if (session.Running && !session.Lost)
                session.Tell(state);
    }

    /// <summary>A copy of the offered extensions, taken under the lock that the late addition also takes.</summary>
    internal string[] OfferedExtensions()
    {
        lock (extensionsLock)
            return [.. Extensions];
    }

    /// <summary>Carries out the late addition that <see cref="AddExtensionAfterNextCount"/> asked for, once.</summary>
    internal void AddPendingExtension()
    {
        lock (extensionsLock)
        {
            if (extensionToAddAfterCount == null)
                return;
            Extensions.Add(extensionToAddAfterCount);
            extensionToAddAfterCount = null;
        }
    }

    public void Dispose()
    {
        if (Interlocked.CompareExchange(ref current, null, this) != this)
            return;
        foreach (var swapchain in Handles.All<SimulatedSwapchain>())
            Images.Destroy(swapchain.Session.Binding, swapchain.Images);
        Handles.Clear();
    }
}
