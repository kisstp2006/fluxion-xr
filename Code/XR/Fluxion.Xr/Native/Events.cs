// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.InteropServices;

namespace Fluxion.Xr.Native;

/// <summary>The start of every event, which says which one it is.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataBaseHeader
{
    public StructureType Type;
    public void* Next;
}

/// <summary>Room for any event: <c>xrPollEvent</c> fills it and the application reads the header to see which event it holds.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataBuffer
{
    private const int VaryingSize = 4000;

    public StructureType Type;
    public void* Next;
    public fixed byte Varying[VaryingSize];
}

/// <summary>Events were dropped because the application did not poll fast enough.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataEventsLost
{
    public StructureType Type;
    public void* Next;
    public uint LostEventCount;
}

/// <summary>The instance will be lost at the given time.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataInstanceLossPending
{
    public StructureType Type;
    public void* Next;
    public long LossTime;
}

/// <summary>A session went to another state.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataSessionStateChanged
{
    public StructureType Type;
    public void* Next;
    public ulong Session;
    public SessionState State;
    public long Time;
}

/// <summary>A reference space will change from the given time, for example when the user recentres.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataReferenceSpaceChangePending
{
    public StructureType Type;
    public void* Next;
    public ulong Session;
    public ReferenceSpaceType ReferenceSpaceType;
    public long ChangeTime;
    public uint PoseValid;
    public Posef PoseInPreviousSpace;
}

/// <summary>The controllers bound to the session's actions changed.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataInteractionProfileChanged
{
    public StructureType Type;
    public void* Next;
    public ulong Session;
}

/// <summary>An eye's visibility mask changed, and the application reads it again (XR_KHR_visibility_mask).</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataVisibilityMaskChangedKHR
{
    public StructureType Type;
    public void* Next;
    public ulong Session;
    public ViewConfigurationType ViewConfigurationType;
    public uint ViewIndex;
}

/// <summary>The display's refresh rate changed (XR_FB_display_refresh_rate).</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct EventDataDisplayRefreshRateChangedFB
{
    public StructureType Type;
    public void* Next;
    public float FromDisplayRefreshRate;
    public float ToDisplayRefreshRate;
}
