// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using System.Runtime.InteropServices;

namespace Fluxion.Xr;

/// <summary>A position and an orientation. The quaternion and the vector have the layout the runtime expects: four and three floats.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Posef
{
    public static readonly Posef Identity = new() { Orientation = Quaternion.Identity };

    public Quaternion Orientation;
    public Vector3 Position;
}

/// <summary>The field of view of one eye, as four angles in radians from the view direction. Left and down are negative.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Fovf
{
    public float AngleLeft;
    public float AngleRight;
    public float AngleUp;
    public float AngleDown;
}

/// <summary>A size in whole pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Extent2Di
{
    public int Width;
    public int Height;
}

/// <summary>A size in metres.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Extent2Df
{
    public float Width;
    public float Height;
}

/// <summary>A position in whole pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Offset2Di
{
    public int X;
    public int Y;
}

/// <summary>A rectangle in whole pixels, by its corner and its size.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Rect2Di
{
    public Offset2Di Offset;
    public Extent2Di Extent;
}
