// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;

namespace Fluxion.Xr.Simulation;

/// <summary>A mesh of a visibility mask: points on the plane one unit in front of the eye, and the indices that join them.</summary>
public sealed record SimulatedMaskMesh(Vector2[] Vertices, uint[] Indices)
{
    public static SimulatedMaskMesh Empty { get; } = new([], []);
}

/// <summary>
/// One eye's visibility mask as the simulated runtime gives it through <c>xrGetVisibilityMaskKHR</c>: the hidden and the visible part of
/// the image as triangle meshes wound counter-clockwise, and the line loop between them, counter-clockwise around the visible part.
/// </summary>
public sealed record SimulatedVisibilityMask(SimulatedMaskMesh Hidden, SimulatedMaskMesh Visible, SimulatedMaskMesh LineLoop)
{
    /// <summary>How many sides the polygon of <see cref="Ellipse"/> has unless it is told otherwise.</summary>
    public const int DefaultSegments = 32;

    private const int Quarters = 4;
    private const int TriangleCorners = 3;

    /// <summary>No mask: every count is zero, as a runtime answers that has none for the eye.</summary>
    public static SimulatedVisibilityMask None { get; } = new(SimulatedMaskMesh.Empty, SimulatedMaskMesh.Empty, SimulatedMaskMesh.Empty);

    /// <summary>
    /// The mask of a round lens: the eye sees the ellipse inscribed in its field of view, as a polygon of <paramref name="segments"/> sides,
    /// and the four corners outside it are hidden. The hidden mesh fans out from each corner to the quarter of the polygon it faces, a
    /// triangle for each side; the visible mesh fans out from the centre; the line loop is the polygon. The count is a multiple of four, so
    /// that every quarter starts and ends on a point of the polygon. Throws <see cref="ArgumentOutOfRangeException"/> for another.
    /// </summary>
    public static SimulatedVisibilityMask Ellipse(Fovf fov, int segments = DefaultSegments)
    {
        if (segments < Quarters || segments % Quarters != 0)
            throw new ArgumentOutOfRangeException(nameof(segments), segments, "The polygon of the ellipse needs a positive multiple of four sides.");
        var left = MathF.Tan(fov.AngleLeft);
        var right = MathF.Tan(fov.AngleRight);
        var down = MathF.Tan(fov.AngleDown);
        var up = MathF.Tan(fov.AngleUp);
        var centre = new Vector2((left + right) / 2f, (down + up) / 2f);
        var radius = new Vector2((right - left) / 2f, (up - down) / 2f);

        var ring = new Vector2[segments];
        for (var point = 0; point < segments; point++)
        {
            var angle = MathF.Tau * point / segments;
            ring[point] = centre + radius * new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
        // The corners in the order of the quarters they face, counter-clockwise from the right: up right, up left, down left, down right.
        Vector2[] corners = [new(right, up), new(left, up), new(left, down), new(right, down)];

        var sidesPerQuarter = segments / Quarters;
        var hidden = new uint[segments * TriangleCorners];
        var visible = new uint[segments * TriangleCorners];
        var loop = new uint[segments];
        for (var side = 0; side < segments; side++)
        {
            var start = (uint)side;
            var end = (uint)((side + 1) % segments);
            var corner = (uint)(segments + side / sidesPerQuarter);
            var first = side * TriangleCorners;
            // The corner is outside the polygon, to the right of the side, so it comes between the side's ends.
            (hidden[first], hidden[first + 1], hidden[first + 2]) = (start, corner, end);
            // The visible mesh's first point is the centre, which shifts the polygon's by one.
            (visible[first], visible[first + 1], visible[first + 2]) = (0, start + 1, end + 1);
            loop[side] = start;
        }
        return new SimulatedVisibilityMask(new SimulatedMaskMesh([.. ring, .. corners], hidden), new SimulatedMaskMesh([centre, .. ring], visible),
                                           new SimulatedMaskMesh(ring, loop));
    }

    internal SimulatedMaskMesh Mesh(VisibilityMaskType type) => type switch
    {
        VisibilityMaskType.HiddenTriangleMesh => Hidden,
        VisibilityMaskType.VisibleTriangleMesh => Visible,
        _ => LineLoop,
    };
}
