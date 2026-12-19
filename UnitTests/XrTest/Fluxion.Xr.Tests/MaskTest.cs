// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using Fluxion.Xr.Simulation;

namespace Fluxion.Xr.Tests;

/// <summary>The eyes' visibility masks: what the simulated runtime gives, the two-call idiom, the event of a change, against the simulated runtime.</summary>
internal static class MaskTest
{
    private const int Eyes = 2;
    private const int TriangleCorners = 3;
    private const int WarmUpFrames = 10;
    private const int MeasuredFrames = 100;
    private const int FinerSegments = SimulatedVisibilityMask.DefaultSegments * 2;

    /// <summary>How far a point may stray outside the view, and the areas from adding up, relative to the view's.</summary>
    private const float Tolerance = 1e-4f;

    /// <summary>The share of the view a round lens hides, as on a real headset: more than a tenth, less than a third.</summary>
    private const float MinHiddenShare = 0.1f;
    private const float MaxHiddenShare = 0.3f;

    private const VisibilityMaskType Hidden = VisibilityMaskType.HiddenTriangleMesh;

    public static void TheSimulatedRuntimeOffersAMask()
    {
        using var rig = new FrameTest.Rig(visibilityMask: true);
        Test.Bool(rig.Session.HasVisibilityMask);
        var headset = rig.Simulated.Headset;
        var mask = new VisibilityMask();
        for (var eye = 0; eye < Eyes; eye++)
        {
            var fov = eye == 0 ? headset.LeftFov : headset.RightFov;
            var viewArea = (MathF.Tan(fov.AngleRight) - MathF.Tan(fov.AngleLeft)) * (MathF.Tan(fov.AngleUp) - MathF.Tan(fov.AngleDown));

            // What the program reads is what the runtime holds.
            var hiddenArea = ReadTriangles(rig.Session, eye, Hidden, mask, fov);
            Test.Bool(mask.Vertices.SequenceEqual(rig.Simulated.VisibilityMask(eye).Hidden.Vertices));
            Test.Bool(mask.Indices.SequenceEqual(rig.Simulated.VisibilityMask(eye).Hidden.Indices));

            // The hidden and the visible meshes tile the view between them, and the lens hides its corners.
            var visibleArea = ReadTriangles(rig.Session, eye, VisibilityMaskType.VisibleTriangleMesh, mask, fov);
            Test.Bool(MathF.Abs(hiddenArea + visibleArea - viewArea) < Tolerance * viewArea);
            Test.Note($"eye {eye}: {hiddenArea / viewArea:P1} of the view hidden");
            Test.Bool(hiddenArea / viewArea is > MinHiddenShare and < MaxHiddenShare);

            // The line loop is the edge between them: one index for each point, counter-clockwise around the visible part.
            Test.Bool(rig.Session.GetVisibilityMask(eye, VisibilityMaskType.LineLoop, mask) == XrResult.Success);
            Test.Bool(!mask.IsEmpty);
            Test.Int(mask.Indices.Length, mask.Vertices.Length);
            Test.Bool(MathF.Abs(LoopArea(mask) - visibleArea) < Tolerance * viewArea);
        }
    }

    public static void TheMaskIsReadInTwoCalls()
    {
        using var rig = new FrameTest.Rig(visibilityMask: true);
        var session = rig.Session;
        var expected = rig.Simulated.VisibilityMask(0).Hidden;

        // Empty arrays ask for the counts.
        Test.Bool(session.GetVisibilityMask(0, Hidden, [], [], out var vertexCount, out var indexCount) == XrResult.Success);
        Test.Int(vertexCount, expected.Vertices.Length);
        Test.Int(indexCount, expected.Indices.Length);

        // An array one short is refused, and the counts come back all the same.
        var vertices = new Vector2[vertexCount];
        var indices = new uint[indexCount];
        Test.Bool(session.GetVisibilityMask(0, Hidden, vertices.AsSpan(1), indices, out vertexCount, out indexCount) == XrResult.ErrorSizeInsufficient);
        Test.Int(vertexCount, expected.Vertices.Length);
        Test.Int(indexCount, expected.Indices.Length);
        Test.Bool(session.GetVisibilityMask(0, Hidden, vertices, indices.AsSpan(1), out vertexCount, out indexCount) == XrResult.ErrorSizeInsufficient);
        Test.Int(indexCount, expected.Indices.Length);

        // Room enough is filled.
        Test.Bool(session.GetVisibilityMask(0, Hidden, vertices, indices, out vertexCount, out indexCount) == XrResult.Success);
        Test.Bool(vertices.AsSpan().SequenceEqual(expected.Vertices));
        Test.Bool(indices.AsSpan().SequenceEqual(expected.Indices));

        // A runtime with no mask for an eye gives an empty one; an eye the headset does not have is the program's mistake.
        rig.Simulated.SetVisibilityMask(1, SimulatedVisibilityMask.None);
        var mask = new VisibilityMask();
        Test.Bool(session.GetVisibilityMask(1, Hidden, mask) == XrResult.Success);
        Test.Bool(mask.IsEmpty && mask.Vertices.IsEmpty);
        Test.Bool(Catch<ArgumentOutOfRangeException>(() => session.GetVisibilityMask(Eyes, Hidden, mask)) != null);
        Test.Bool(Catch<ArgumentOutOfRangeException>(() => session.GetVisibilityMask(-1, Hidden, mask)) != null);
    }

    public static void AChangedMaskIsAnEvent()
    {
        using var rig = new FrameTest.Rig(visibilityMask: true);
        var mask = new VisibilityMask();
        Test.Bool(rig.Session.GetVisibilityMask(1, Hidden, mask) == XrResult.Success);
        var indicesBefore = mask.Indices.Length;

        var finer = SimulatedVisibilityMask.Ellipse(rig.Simulated.Headset.RightFov, FinerSegments);
        rig.Simulated.SetVisibilityMask(1, finer);
        Test.Bool(rig.Instance.PollEvent(out var changed));
        Test.Bool(changed.Kind == XrEventKind.VisibilityMaskChanged);
        Test.Bool(changed.Session == rig.Session);
        Test.Bool(changed.ViewConfiguration == ViewConfigurationType.PrimaryStereo);
        Test.Int(changed.ViewIndex, 1);
        Test.Bool(!rig.Instance.PollEvent(out _));

        // Read again, the mask is the new one, in arrays grown for it; the other eye's is as it was.
        Test.Bool(rig.Session.GetVisibilityMask(changed.ViewIndex, Hidden, mask) == XrResult.Success);
        Test.Bool(mask.Indices.Length > indicesBefore);
        Test.Bool(mask.Vertices.SequenceEqual(finer.Hidden.Vertices));
        Test.Bool(mask.Indices.SequenceEqual(finer.Hidden.Indices));
        Test.Bool(rig.Session.GetVisibilityMask(0, Hidden, mask) == XrResult.Success);
        Test.Bool(mask.Indices.SequenceEqual(rig.Simulated.VisibilityMask(0).Hidden.Indices));
    }

    public static void WithoutTheExtensionThereIsNoMask()
    {
        // A runtime that does not offer it leaves it out of the instance that asks for it.
        using (var simulated = new SimulatedRuntime(SimulatedHeadset.Default))
        {
            simulated.Extensions.Remove(XrExtensions.VisibilityMask);
            using var instance = FrameTest.Rig.MakeInstance(simulated, depth: false, visibilityMask: true);
            Test.Bool(!instance.Has(XrExtensions.VisibilityMask));
        }

        // An instance that did not ask for it reads no mask and is told of no change.
        using var rig = new FrameTest.Rig();
        Test.Bool(!rig.Session.HasVisibilityMask);
        var refused = Catch<InvalidOperationException>(() => rig.Session.GetVisibilityMask(0, Hidden, new VisibilityMask()));
        Test.Contains(refused?.Message, XrExtensions.VisibilityMask);
        rig.Simulated.SetVisibilityMask(0, SimulatedVisibilityMask.None);
        Test.Bool(!rig.Instance.PollEvent(out _));
    }

    public static void ALostSessionAnswersForItsMask()
    {
        using var rig = new FrameTest.Rig(visibilityMask: true);
        var mask = new VisibilityMask();
        Test.Bool(rig.Session.GetVisibilityMask(0, Hidden, mask) == XrResult.Success && !mask.IsEmpty);
        rig.Simulated.Lose();
        Test.Bool(rig.Session.GetVisibilityMask(0, Hidden, mask) == XrResult.ErrorSessionLost);
        Test.Bool(rig.Session.IsLost);
        Test.Bool(mask.IsEmpty);
    }

    public static void ASteadyFrameReadingAChangedMaskAllocatesNothing()
    {
        using var rig = new FrameTest.Rig(visibilityMask: true);
        var headset = rig.Simulated.Headset;
        SimulatedVisibilityMask[] coarse = [SimulatedVisibilityMask.Ellipse(headset.LeftFov), SimulatedVisibilityMask.Ellipse(headset.RightFov)];
        SimulatedVisibilityMask[] finer = [SimulatedVisibilityMask.Ellipse(headset.LeftFov, FinerSegments), SimulatedVisibilityMask.Ellipse(headset.RightFov, FinerSegments)];
        VisibilityMask[] masks = [new(), new()];
        var views = new ProjectionView[Eyes];
        var frame = 0;
        var failures = 0;
        var changes = 0;
        void RunOne()
        {
            // Each frame one eye's mask changes, finer and coarser in turn, and the program reads it again when it is told.
            var eye = frame % Eyes;
            rig.Simulated.SetVisibilityMask(eye, frame / Eyes % 2 == 0 ? finer[eye] : coarse[eye]);
            frame++;
            while (rig.Instance.PollEvent(out var polled))
            {
                if (polled.Kind != XrEventKind.VisibilityMaskChanged)
                    continue;
                changes++;
                var mask = masks[polled.ViewIndex];
                if (rig.Session.GetVisibilityMask(polled.ViewIndex, Hidden, mask) != XrResult.Success || mask.IsEmpty)
                    failures++;
            }
            if (FrameTest.RunFrame(rig, views, out _) != XrResult.Success)
                failures++;
        }

        for (var warmUp = 0; warmUp < WarmUpFrames; warmUp++)
            RunOne();
        Test.Int(failures, 0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var measured = 0; measured < MeasuredFrames; measured++)
            RunOne();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Test.Int(failures, 0);
        Test.Int(changes, WarmUpFrames + MeasuredFrames);
        Test.Note($"{allocated} bytes allocated over {MeasuredFrames} frames, each reading a changed mask again");
        Test.Int(allocated, 0);
    }

    // Reads a triangle mesh and checks what a program relies on: whole triangles, indices that name points, points inside the eye's
    // view, and every triangle wound counter-clockwise. Gives the area the triangles cover.
    private static float ReadTriangles(XrSession session, int eye, VisibilityMaskType type, VisibilityMask mask, Fovf fov)
    {
        Test.Bool(session.GetVisibilityMask(eye, type, mask) == XrResult.Success);
        Test.Int(mask.ViewIndex, eye);
        Test.Bool(mask.Type == type);
        Test.Bool(!mask.IsEmpty);
        Test.Int(mask.Indices.Length % TriangleCorners, 0);

        var vertices = mask.Vertices;
        var indices = mask.Indices;
        var inside = true;
        foreach (var vertex in vertices)
            inside &= vertex.X > MathF.Tan(fov.AngleLeft) - Tolerance && vertex.X < MathF.Tan(fov.AngleRight) + Tolerance
                      && vertex.Y > MathF.Tan(fov.AngleDown) - Tolerance && vertex.Y < MathF.Tan(fov.AngleUp) + Tolerance;
        var named = true;
        var counterClockwise = true;
        var area = 0f;
        for (var first = 0; first + TriangleCorners <= indices.Length; first += TriangleCorners)
        {
            var corners = indices.Slice(first, TriangleCorners);
            if (corners[0] >= vertices.Length || corners[1] >= vertices.Length || corners[2] >= vertices.Length)
            {
                named = false;
                continue;
            }
            var triangle = Cross(vertices[(int)corners[1]] - vertices[(int)corners[0]], vertices[(int)corners[2]] - vertices[(int)corners[0]]) / 2f;
            counterClockwise &= triangle > 0f;
            area += triangle;
        }
        Test.Bool(inside);
        Test.Bool(named);
        Test.Bool(counterClockwise);
        return area;
    }

    // The area a line loop encloses, positive when it runs counter-clockwise.
    private static float LoopArea(VisibilityMask mask)
    {
        var vertices = mask.Vertices;
        var indices = mask.Indices;
        var area = 0f;
        for (var point = 0; point < indices.Length; point++)
            area += Cross(vertices[(int)indices[point]], vertices[(int)indices[(point + 1) % indices.Length]]) / 2f;
        return area;
    }

    private static float Cross(Vector2 first, Vector2 second) => first.X * second.Y - first.Y * second.X;

    private static T? Catch<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return null;
        }
        catch (T exception)
        {
            return exception;
        }
    }
}
