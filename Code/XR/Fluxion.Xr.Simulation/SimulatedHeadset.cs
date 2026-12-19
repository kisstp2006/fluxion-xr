// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr.Simulation;

/// <summary>The headset a <see cref="SimulatedRuntime"/> pretends to have: its name, its screens, its eyes and the controllers it comes with.</summary>
/// <param name="Name">The system name.</param>
/// <param name="RecommendedWidth">The image width recommended for one eye, in pixels.</param>
/// <param name="RecommendedHeight">The image height recommended for one eye, in pixels.</param>
/// <param name="MaxWidth">The widest image one eye can have.</param>
/// <param name="MaxHeight">The tallest image one eye can have.</param>
/// <param name="LeftFov">The left eye's field of view.</param>
/// <param name="RightFov">The right eye's field of view.</param>
/// <param name="EyeDistance">The distance between the eyes, in metres.</param>
/// <param name="RefreshRates">The refresh rates the display supports, in hertz.</param>
/// <param name="InteractionProfile">The path of the interaction profile of the controllers it comes with.</param>
public sealed record SimulatedHeadset(string Name, uint RecommendedWidth, uint RecommendedHeight, uint MaxWidth, uint MaxHeight,
    Fovf LeftFov, Fovf RightFov, float EyeDistance, float[] RefreshRates, string InteractionProfile)
{
    /// <summary>The size of the play area in metres, or null for a headset that has none, whose stage bounds the runtime answers as unavailable.</summary>
    public Extent2Df? StageBounds { get; init; } = new Extent2Df { Width = 3f, Height = 2.5f };

    /// <summary>The left eye's visibility mask, or null for that of a round lens: <see cref="SimulatedVisibilityMask.Ellipse"/> of <see cref="LeftFov"/>.</summary>
    public SimulatedVisibilityMask? LeftMask { get; init; }

    /// <summary>The right eye's visibility mask, or null for <see cref="SimulatedVisibilityMask.Ellipse"/> of <see cref="RightFov"/>.</summary>
    public SimulatedVisibilityMask? RightMask { get; init; }

    /// <summary>A headset with the figures of a current standalone one.</summary>
    public static SimulatedHeadset Default { get; } = new("Fluxion Simulated Headset", 1832, 1920, 2064, 2208,
        new Fovf { AngleLeft = -0.9f, AngleRight = 0.8f, AngleUp = 0.9f, AngleDown = -1.0f },
        new Fovf { AngleLeft = -0.8f, AngleRight = 0.9f, AngleUp = 0.9f, AngleDown = -1.0f },
        0.063f, [72f, 90f, 120f], XrPaths.OculusTouch);
}
