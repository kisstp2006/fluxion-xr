// SPDX-License-Identifier: BSD-3-Clause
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

    private static SimulatedRuntime? current;

    private readonly object extensionsLock = new();
    private string? extensionToAddAfterCount;

    /// <summary>Makes the simulated runtime. Throws <see cref="InvalidOperationException"/> while another one lives.</summary>
    public SimulatedRuntime(SimulatedHeadset headset)
    {
        ArgumentNullException.ThrowIfNull(headset);
        Headset = headset;
        Extensions = [XrExtensions.D3D11, XrExtensions.D3D12, XrExtensions.Vulkan2, XrExtensions.Depth, XrExtensions.RefreshRate, XrExtensions.TouchPlus];
        if (Interlocked.CompareExchange(ref current, this, null) != null)
            throw new InvalidOperationException("A simulated runtime already exists: dispose it before making another.");
        Runtime = XrRuntime.FromGetInstanceProcAddr((nint)(delegate* unmanaged<ulong, byte*, nint*, XrResult>)&Entry.GetInstanceProcAddr,
                                                    RuntimeName, XrVersion.Make(1, 0, 34));
    }

    internal static SimulatedRuntime? Current => Volatile.Read(ref current);

    /// <summary>The runtime as a program under test loads it.</summary>
    public XrRuntime Runtime { get; }

    public SimulatedHeadset Headset { get; }

    /// <summary>Whether a headset is connected. While it is not, <c>xrGetSystem</c> answers <see cref="XrResult.ErrorFormFactorUnavailable"/>.</summary>
    public bool HeadsetConnected { get; set; } = true;

    /// <summary>The extensions the runtime offers: all of <see cref="XrExtensions"/> to begin with.</summary>
    public List<string> Extensions { get; }

    internal HandleTable Handles { get; } = new();

    /// <summary>How many instances are alive: made and not yet destroyed.</summary>
    public int LiveInstanceCount => Handles.All<SimulatedInstance>().Count();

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

    /// <summary>Adds the event to the queue of every instance.</summary>
    internal void Post(SimulatedEvent simulatedEvent)
    {
        foreach (var instance in Handles.All<SimulatedInstance>())
            instance.Post(simulatedEvent);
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
        Handles.Clear();
    }
}
