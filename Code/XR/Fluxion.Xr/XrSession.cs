// SPDX-License-Identifier: BSD-3-Clause
using Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// A session ties a program's graphics device to the headset. Its state follows the events the program reads with
/// <see cref="XrInstance.PollEvent"/>. Disposing a session never throws, even when the session was lost; the instance disposes the sessions
/// that are left when it is disposed itself.
/// </summary>
public sealed unsafe class XrSession : IDisposable
{
    private readonly float[] refreshRates;
    private float refreshRate;
    private bool disposed;

    internal XrSession(XrSystem system, GraphicsBinding binding, ulong handle)
    {
        System = system;
        Binding = binding;
        Handle = handle;
        refreshRates = system.Instance.Has(XrExtensions.RefreshRate) ? ReadRefreshRates() : [];
    }

    public XrSystem System { get; }

    public GraphicsBinding Binding { get; }

    /// <summary>The state the last event for this session told. It is <see cref="SessionState.Unknown"/> until the first one is read.</summary>
    public SessionState State { get; private set; }

    /// <summary>Whether <see cref="Begin"/> was accepted and <see cref="End"/> has not been yet.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Whether the runtime has lost the session: it announced the loss or answered a call with <see cref="XrResult.ErrorSessionLost"/>.</summary>
    public bool IsLost { get; private set; }

    internal ulong Handle { get; }

    /// <summary>The refresh rates of the display, in hertz. Empty unless the instance enabled <see cref="XrExtensions.RefreshRate"/>.</summary>
    public ReadOnlySpan<float> RefreshRates => refreshRates;

    /// <summary>
    /// The display's refresh rate now, in hertz, or 0 without <see cref="XrExtensions.RefreshRate"/>. A session the runtime cannot answer for
    /// gives the last rate it knew.
    /// </summary>
    public float RefreshRate
    {
        get
        {
            var functions = Functions;
            if (!System.Instance.Has(XrExtensions.RefreshRate))
                return 0f;
            float rate;
            if (functions.GetDisplayRefreshRateFB(Handle, &rate) >= 0)
                refreshRate = rate;
            return refreshRate;
        }
    }

    private XrFunctions Functions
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

    /// <summary>Destroys the session. Whatever the runtime answers, the session is gone afterwards; disposing again does nothing.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        var functions = Functions;
        disposed = true;
        functions.DestroySession(Handle);
        System.Instance.Release(this);
    }

    internal void Update(SessionState state)
    {
        State = state;
        if (state == SessionState.LossPending)
            IsLost = true;
    }

    private void Check(XrResult result, string call)
    {
        if (result == XrResult.ErrorSessionLost)
            IsLost = true;
        XrException.ThrowIfFailed(result, call);
    }

    private float[] ReadRefreshRates()
    {
        var functions = System.Instance.Functions;
        var session = Handle;
        return Enumerate.Items<float>("xrEnumerateDisplayRefreshRatesFB", null, (capacity, count, items) => functions.EnumerateDisplayRefreshRatesFB(session, capacity, count, items));
    }
}
