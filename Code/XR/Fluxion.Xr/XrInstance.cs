// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// A connection to an OpenXR runtime. It owns the objects made from it: disposing the instance disposes them first, and an object
/// used after it was disposed throws <see cref="ObjectDisposedException"/>.
/// </summary>
public sealed unsafe class XrInstance : IDisposable
{
    private readonly XrFunctions functions;
    private readonly string[] extensions;
    private readonly List<IDisposable> children = [];
    private bool disposed;

    private XrInstance(XrRuntime runtime, XrFunctions functions, ulong handle, string[] extensions, string runtimeName, ulong runtimeVersion)
    {
        Runtime = runtime;
        this.functions = functions;
        Handle = handle;
        this.extensions = extensions;
        RuntimeName = runtimeName;
        RuntimeVersion = runtimeVersion;
    }

    public XrRuntime Runtime { get; }

    /// <summary>The runtime's own name for itself, which can differ from the name in its manifest.</summary>
    public string RuntimeName { get; }

    public ulong RuntimeVersion { get; }

    /// <summary>The extensions that are enabled.</summary>
    public IReadOnlyList<string> Extensions => extensions;

    /// <summary>
    /// Whether the runtime has lost the instance: a call answered <see cref="XrResult.ErrorInstanceLost"/>. A lost instance cannot be used any
    /// more, and neither can its sessions, which are lost with it; everything can still be disposed. The runtime announces the loss ahead
    /// with an <see cref="XrEventKind.InstanceLossPending"/> event, which does not turn this true by itself.
    /// </summary>
    public bool IsLost { get; private set; }

    internal ulong Handle { get; }

    internal XrFunctions Functions
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return functions;
        }
    }

    /// <summary>
    /// Makes an instance with the extensions wanted that the runtime offers. Throws <see cref="XrException"/> when a required extension is
    /// not offered or the runtime refuses to make the instance.
    /// </summary>
    public static XrInstance Create(XrRuntime runtime, InstanceOptions options)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(options);

        var global = XrGlobalFunctions.Load(runtime.GetInstanceProcAddr);
        var offered = OfferedExtensions(global);
        foreach (var required in options.RequiredExtensions)
            if (!offered.Contains(required))
                throw new XrException(XrResult.ErrorExtensionNotPresent, $"xrCreateInstance (the runtime does not offer {required})");
        var enabled = options.Extensions.Concat(options.RequiredExtensions).Where(offered.Contains).Distinct().ToArray();

        var handle = CreateHandle(global, options, enabled);
        // Looked up first and alone: whatever goes wrong afterwards, the instance can still be destroyed.
        var destroyInstance = (delegate* unmanaged<ulong, XrResult>)new FunctionLookup(runtime.GetInstanceProcAddr, handle).Required("xrDestroyInstance"u8);
        try
        {
            var functions = XrFunctions.Load(runtime.GetInstanceProcAddr, handle, enabled);
            var properties = new InstanceProperties { Type = StructureType.InstanceProperties };
            XrException.ThrowIfFailed(functions.GetInstanceProperties(handle, &properties), "xrGetInstanceProperties");
            return new XrInstance(runtime, functions, handle, enabled, Utf8Text.Read(properties.RuntimeName, Limits.MaxRuntimeNameSize), properties.RuntimeVersion);
        }
        catch
        {
            destroyInstance(handle);
            throw;
        }
    }

    /// <summary>The extensions the runtime offers, asked without making an instance, so with no headset connected too.</summary>
    public static IReadOnlySet<string> OfferedBy(XrRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        return OfferedExtensions(XrGlobalFunctions.Load(runtime.GetInstanceProcAddr));
    }

    /// <summary>Whether the extension is enabled.</summary>
    public bool Has(string extension) => Array.IndexOf(extensions, extension) >= 0;

    /// <summary>
    /// Takes the next event the runtime has, if there is one. Meant for the frame loop, it never throws for the runtime's answers: it says
    /// false when there is no event and also when the runtime cannot deliver one, and a lost instance (<see cref="XrResult.ErrorInstanceLost"/>)
    /// turns <see cref="IsLost"/> true, as it does for the sessions, so a loop that polls and then checks <see cref="IsLost"/> sees every
    /// loss. Events still waiting when the instance is lost are delivered first.
    /// </summary>
    public bool PollEvent(out XrEvent xrEvent)
    {
        var buffer = new EventDataBuffer { Type = StructureType.EventDataBuffer };
        var result = Track(Functions.PollEvent(Handle, &buffer));
        if (result < 0 || result == XrResult.EventUnavailable)
        {
            xrEvent = default;
            return false;
        }
        xrEvent = Decode(&buffer);
        if (xrEvent is { Kind: XrEventKind.SessionStateChanged, Session: { } session })
            session.Update(xrEvent.State);
        return true;
    }

    /// <summary>The runtime's handle for a path string. Throws <see cref="ArgumentException"/> for a string that breaks the rules of paths.</summary>
    public ulong StringToPath(string path)
    {
        XrPaths.ThrowIfInvalid(path, nameof(path));
        var bytes = Encoding.UTF8.GetBytes(path + '\0');
        ulong handle;
        fixed (byte* text = bytes)
            XrException.ThrowIfFailed(Functions.StringToPath(Handle, text, &handle), "xrStringToPath");
        return handle;
    }

    /// <summary>
    /// Makes an action set. Both names are checked before the runtime is asked: the name must use lower case ASCII letters, digits, '-',
    /// '_' and '.' only, and be no longer than 63 bytes; the localized name, which the user sees, must not be empty and must be no longer
    /// than 127 bytes in UTF-8. Throws <see cref="ArgumentException"/> naming the rule that is broken. A higher
    /// <paramref name="priority"/> wins when two synced sets bind the same input.
    /// </summary>
    public XrActionSet CreateActionSet(string name, string localizedName, uint priority = 0)
    {
        var functions = Functions;
        ActionNames.ThrowIfInvalid(name, Limits.MaxActionSetNameSize, "an action set name", nameof(name));
        ActionNames.ThrowIfInvalidLocalized(localizedName, Limits.MaxLocalizedActionSetNameSize, "an action set's localized name", nameof(localizedName));
        var info = new ActionSetCreateInfo { Type = StructureType.ActionSetCreateInfo, Priority = priority };
        Utf8Text.Write(info.ActionSetName, Limits.MaxActionSetNameSize, name, nameof(name));
        Utf8Text.Write(info.LocalizedActionSetName, Limits.MaxLocalizedActionSetNameSize, localizedName, nameof(localizedName));
        ulong handle;
        XrException.ThrowIfFailed(functions.CreateActionSet(Handle, &info, &handle), "xrCreateActionSet");
        var set = new XrActionSet(this, handle, name);
        Adopt(set);
        return set;
    }

    /// <summary>
    /// Suggests what the actions are bound to on one kind of controller. A later suggestion for the same kind replaces an earlier one. The
    /// runtime uses the suggestions for the controllers it has and ignores the rest. Suggestions come before the actions' sets are
    /// attached to a session: after that the runtime answers <see cref="XrResult.ErrorActionsetsAlreadyAttached"/>. Throws
    /// <see cref="ArgumentException"/> for a path that breaks the rules of paths, <see cref="InvalidOperationException"/> for
    /// <see cref="XrPaths.MetaTouchPlus"/> unless the instance enabled <see cref="XrExtensions.TouchPlus"/>, and <see cref="XrException"/>
    /// when the runtime refuses, with <see cref="XrResult.ErrorPathUnsupported"/> for a profile it does not know.
    /// </summary>
    public void SuggestBindings(string interactionProfile, ReadOnlySpan<ActionBinding> bindings)
    {
        var functions = Functions;
        if (interactionProfile == XrPaths.MetaTouchPlus && !Has(XrExtensions.TouchPlus))
            throw new InvalidOperationException($"The instance was made without {XrExtensions.TouchPlus}, which {XrPaths.MetaTouchPlus} needs: ask for it in InstanceOptions.Extensions.");
        var profile = StringToPath(interactionProfile);
        var native = new ActionSuggestedBinding[bindings.Length];
        for (var index = 0; index < bindings.Length; index++)
        {
            var action = bindings[index].Action ?? throw new ArgumentException("A binding names no action.", nameof(bindings));
            if (action.Set.Instance != this)
                throw new ArgumentException($"The action \"{action.Name}\" belongs to another instance.", nameof(bindings));
            native[index] = new ActionSuggestedBinding { Action = action.LiveHandle, Binding = StringToPath(bindings[index].Path) };
        }
        fixed (ActionSuggestedBinding* suggested = native)
        {
            var info = new InteractionProfileSuggestedBinding
            {
                Type = StructureType.InteractionProfileSuggestedBinding,
                InteractionProfile = profile,
                CountSuggestedBindings = (uint)native.Length,
                SuggestedBindings = suggested,
            };
            XrException.ThrowIfFailed(functions.SuggestInteractionProfileBindings(Handle, &info), "xrSuggestInteractionProfileBindings");
        }
    }

    /// <summary>The string of a path handle.</summary>
    public string PathToString(ulong path)
    {
        var functionTable = Functions;
        var bytes = Enumerate.Items<byte>("xrPathToString", null, (capacity, count, items) => functionTable.PathToString(Handle, path, capacity, count, items));
        return Encoding.UTF8.GetString(bytes, 0, bytes.Length > 0 && bytes[^1] == 0 ? bytes.Length - 1 : bytes.Length);
    }

    /// <summary>
    /// Finds the system of the form factor. Answers false with the runtime's result when there is none, which is
    /// <see cref="XrResult.ErrorFormFactorUnavailable"/> while no headset is connected; any other failure throws.
    /// </summary>
    public bool TryGetSystem(FormFactor formFactor, [NotNullWhen(true)] out XrSystem? system, out XrResult result)
    {
        var info = new SystemGetInfo { Type = StructureType.SystemGetInfo, FormFactor = formFactor };
        ulong systemId;
        result = Functions.GetSystem(Handle, &info, &systemId);
        if (result is XrResult.ErrorFormFactorUnavailable or XrResult.ErrorFormFactorUnsupported)
        {
            system = null;
            return false;
        }
        XrException.ThrowIfFailed(result, "xrGetSystem");
        system = new XrSystem(this, systemId);
        return true;
    }

    /// <summary>
    /// Disposes what was made from the instance, newest first, then the instance. A child that throws does not keep the others or the
    /// instance from being disposed: the exceptions come together as an <see cref="AggregateException"/> once everything is gone.
    /// Disposing again does nothing.
    /// </summary>
    public void Dispose()
    {
        if (disposed)
            return;
        List<Exception>? failures = null;
        while (children.Count > 0)
        {
            var child = children[^1];
            children.RemoveAt(children.Count - 1);
            try
            {
                child.Dispose();
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(exception);
            }
        }
        disposed = true;
        functions.DestroyInstance(Handle);
        if (failures != null)
            throw new AggregateException("Objects of the instance failed to dispose.", failures);
    }

    private XrSession? FindSession(ulong handle)
    {
        foreach (var child in children)
            if (child is XrSession session && session.Handle == handle)
                return session;
        return null;
    }

    /// <summary>Notes what a call answered, a loss of the instance included, and gives the answer back.</summary>
    internal XrResult Track(XrResult result)
    {
        if (result == XrResult.ErrorInstanceLost)
            IsLost = true;
        return result;
    }

    /// <summary>Makes the instance responsible for disposing <paramref name="child"/> when it is disposed itself.</summary>
    internal void Adopt(IDisposable child) => children.Add(child);

    /// <summary>Lets go of a child that was disposed on its own.</summary>
    internal void Release(IDisposable child) => children.Remove(child);

    private static HashSet<string> OfferedExtensions(XrGlobalFunctions global)
    {
        var properties = Enumerate.Items<ExtensionProperties>("xrEnumerateInstanceExtensionProperties", StructureType.ExtensionProperties,
            (capacity, count, items) => global.EnumerateInstanceExtensionProperties(null, capacity, count, items));
        var names = new HashSet<string>(properties.Length);
        foreach (var property in properties)
        {
            var copy = property;
            names.Add(Utf8Text.Read(copy.ExtensionName, Limits.MaxExtensionNameSize));
        }
        return names;
    }

    private static ulong CreateHandle(XrGlobalFunctions global, InstanceOptions options, string[] enabled)
    {
        var info = new InstanceCreateInfo
        {
            Type = StructureType.InstanceCreateInfo,
            ApplicationInfo = { ApplicationVersion = options.ApplicationVersion, EngineVersion = options.EngineVersion, ApiVersion = options.ApiVersion },
            EnabledExtensionCount = (uint)enabled.Length,
        };
        Utf8Text.Write(info.ApplicationInfo.ApplicationName, Limits.MaxApplicationNameSize, options.ApplicationName, nameof(options.ApplicationName));
        Utf8Text.Write(info.ApplicationInfo.EngineName, Limits.MaxEngineNameSize, options.EngineName, nameof(options.EngineName));

        // The extension names go in one block of memory: an array of pointers, then the names they point to.
        var textSize = enabled.Sum(name => Encoding.UTF8.GetByteCount(name) + 1);
        var block = (byte*)NativeMemory.Alloc((nuint)(enabled.Length * sizeof(byte*) + textSize));
        try
        {
            var pointers = (byte**)block;
            var text = block + enabled.Length * sizeof(byte*);
            for (var index = 0; index < enabled.Length; index++)
            {
                pointers[index] = text;
                text += Encoding.UTF8.GetBytes(enabled[index], new Span<byte>(text, Encoding.UTF8.GetByteCount(enabled[index])));
                *text++ = 0;
            }
            info.EnabledExtensionNames = pointers;

            ulong handle;
            XrException.ThrowIfFailed(global.CreateInstance(&info, &handle), "xrCreateInstance");
            return handle;
        }
        finally
        {
            NativeMemory.Free(block);
        }
    }

    private XrEvent Decode(EventDataBuffer* buffer)
    {
        var type = buffer->Type;
        switch (type)
        {
            case StructureType.EventDataSessionStateChanged:
                var stateChanged = (EventDataSessionStateChanged*)buffer;
                return new XrEvent { Kind = XrEventKind.SessionStateChanged, Time = stateChanged->Time, State = stateChanged->State, Session = FindSession(stateChanged->Session), RawType = (int)type };
            case StructureType.EventDataInstanceLossPending:
                return new XrEvent { Kind = XrEventKind.InstanceLossPending, Time = ((EventDataInstanceLossPending*)buffer)->LossTime, RawType = (int)type };
            case StructureType.EventDataReferenceSpaceChangePending:
                var spaceChange = (EventDataReferenceSpaceChangePending*)buffer;
                return new XrEvent { Kind = XrEventKind.ReferenceSpaceChangePending, Time = spaceChange->ChangeTime, SpaceType = spaceChange->ReferenceSpaceType, RawType = (int)type };
            case StructureType.EventDataInteractionProfileChanged:
                return new XrEvent { Kind = XrEventKind.InteractionProfileChanged, RawType = (int)type };
            case StructureType.EventDataEventsLost:
                return new XrEvent { Kind = XrEventKind.EventsLost, LostCount = ((EventDataEventsLost*)buffer)->LostEventCount, RawType = (int)type };
            case StructureType.EventDataDisplayRefreshRateChangedFB:
                var rate = (EventDataDisplayRefreshRateChangedFB*)buffer;
                return new XrEvent { Kind = XrEventKind.RefreshRateChanged, FromRate = rate->FromDisplayRefreshRate, ToRate = rate->ToDisplayRefreshRate, RawType = (int)type };
            case StructureType.EventDataVisibilityMaskChangedKHR:
                var maskChanged = (EventDataVisibilityMaskChangedKHR*)buffer;
                return new XrEvent
                {
                    Kind = XrEventKind.VisibilityMaskChanged,
                    Session = FindSession(maskChanged->Session),
                    ViewConfiguration = maskChanged->ViewConfigurationType,
                    ViewIndex = (int)maskChanged->ViewIndex,
                    RawType = (int)type,
                };
            default:
                return new XrEvent { Kind = XrEventKind.Other, RawType = (int)type };
        }
    }
}
