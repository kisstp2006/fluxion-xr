// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;

namespace Fluxion.Xr;

/// <summary>
/// One eye's visibility mask as <see cref="XrSession.GetVisibilityMask(int, VisibilityMaskType, VisibilityMask)"/> read it last. The program
/// keeps it and has it filled again in place: its arrays grow when a mask needs more room and are reused otherwise, so reading a mask
/// again allocates nothing. The points lie on the plane one unit in front of the eye, in the eye's view: x to the right, from the tangent
/// of the eye's <see cref="Fovf.AngleLeft"/> to that of its <see cref="Fovf.AngleRight"/>, and y up, from the tangent of
/// <see cref="Fovf.AngleDown"/> to that of <see cref="Fovf.AngleUp"/>. Triangles wind counter-clockwise as the eye sees them.
/// </summary>
public sealed class VisibilityMask
{
    private Vector2[] vertices = [];
    private uint[] indices = [];
    private int vertexCount;
    private int indexCount;

    /// <summary>The eye the mask was read for: 0 the left, 1 the right.</summary>
    public int ViewIndex { get; private set; }

    public VisibilityMaskType Type { get; private set; }

    public ReadOnlySpan<Vector2> Vertices => vertices.AsSpan(0, vertexCount);

    /// <summary>Three for each triangle of a mesh; for a <see cref="VisibilityMaskType.LineLoop"/>, one for each point, in order.</summary>
    public ReadOnlySpan<uint> Indices => indices.AsSpan(0, indexCount);

    /// <summary>Whether the mask holds nothing: the runtime has none for the eye, or the read failed.</summary>
    public bool IsEmpty => indexCount == 0;

    internal Span<Vector2> VertexRoom => vertices;

    internal Span<uint> IndexRoom => indices;

    /// <summary>Starts a read for the eye and the type: the mask holds nothing until <see cref="Fill"/>.</summary>
    internal void Clear(int viewIndex, VisibilityMaskType type)
    {
        ViewIndex = viewIndex;
        Type = type;
        vertexCount = 0;
        indexCount = 0;
    }

    /// <summary>Gives the arrays room for at least the counts, keeping them where they are big enough already.</summary>
    internal void Reserve(int neededVertices, int neededIndices)
    {
        if (vertices.Length < neededVertices)
            vertices = new Vector2[neededVertices];
        if (indices.Length < neededIndices)
            indices = new uint[neededIndices];
    }

    /// <summary>Ends a read: the runtime wrote this many vertices and indices into the start of the arrays.</summary>
    internal void Fill(int writtenVertices, int writtenIndices)
    {
        vertexCount = writtenVertices;
        indexCount = writtenIndices;
    }
}
