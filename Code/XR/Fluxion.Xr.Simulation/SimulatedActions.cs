// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>What a test has set for one input path of a controller. It holds every shape of value, so an action of any type can read it.</summary>
internal sealed class SimulatedInput
{
    /// <summary>The value at or above which a float input counts as pressed for a boolean action.</summary>
    internal const float PressedThreshold = 0.5f;

    internal bool Pressed { get; private set; }

    internal float Value { get; private set; }

    internal Vector2 Axes { get; private set; }

    internal void Set(bool pressed)
    {
        Pressed = pressed;
        Value = pressed ? 1f : 0f;
        Axes = new Vector2(Value, 0f);
    }

    internal void Set(float value)
    {
        Value = value;
        Pressed = value >= PressedThreshold;
        Axes = new Vector2(value, 0f);
    }

    internal void Set(Vector2 axes)
    {
        Axes = axes;
        Value = axes.Length();
        Pressed = Value >= PressedThreshold;
    }
}

/// <summary>Which pose of a hand an input path stands for.</summary>
internal enum HandPose
{
    None,
    Grip,
    Aim,
}

/// <summary>One path an action is bound to, worked out when the action sets were attached.</summary>
internal sealed class SimulatedBinding(string path, int hand, HandPose pose, bool haptic, SimulatedInput? input, uint subactionMask)
{
    /// <summary>The path as it was suggested.</summary>
    internal string Path { get; } = path;

    /// <summary>0 for the left hand, 1 for the right hand, -1 for a path that is on neither.</summary>
    internal int Hand { get; } = hand;

    internal HandPose Pose { get; } = pose;

    /// <summary>Whether the path is a haptic output.</summary>
    internal bool Haptic { get; } = haptic;

    /// <summary>The input the path reads, or null for a pose or an output.</summary>
    internal SimulatedInput? Input { get; } = input;

    /// <summary>Bit n is set when the path is under the action's subaction path number n.</summary>
    internal uint SubactionMask { get; } = subactionMask;

    /// <summary>Whether a state asked for with the subaction slot (0 for all, then 1, 2, and so on for the action's own paths) reads this path.</summary>
    internal bool InSlot(int slot) => slot == 0 || (SubactionMask >> (slot - 1) & 1) != 0;
}

/// <summary>What an action reads in one subaction slot after the last sync.</summary>
internal struct SimulatedActionState
{
    internal bool Active;
    internal bool Boolean;
    internal float Float;
    internal Vector2 Axes;
    internal bool Changed;
    internal long ChangeTime;
}

/// <summary>An action set of the simulated runtime.</summary>
internal sealed class SimulatedActionSet(SimulatedInstance instance, string name, string localizedName)
    : SimulatedObject(ObjectType.ActionSet)
{
    internal SimulatedInstance Instance { get; } = instance;

    internal string Name { get; } = name;

    internal string LocalizedName { get; } = localizedName;

    internal List<SimulatedAction> Actions { get; } = [];

    /// <summary>The handle of the session the set was attached to, or 0; the session may be gone since.</summary>
    internal ulong AttachedSession { get; set; }

    /// <summary>Whether the set was ever attached to a session: from then on, for as long as the set lives, it takes no more actions or bindings.</summary>
    internal bool EverAttached { get; set; }
}

/// <summary>An action of the simulated runtime: what it is bound to and what it read at the last sync.</summary>
internal sealed class SimulatedAction(SimulatedActionSet set, string name, string localizedName, ActionType type, ulong[] subactionPaths)
    : SimulatedObject(ObjectType.Action)
{
    internal SimulatedActionSet Set { get; } = set;

    internal string Name { get; } = name;

    internal string LocalizedName { get; } = localizedName;

    internal ActionType Kind { get; } = type;

    internal ulong[] SubactionPaths { get; } = subactionPaths;

    /// <summary>The paths suggested for each interaction profile, by the profile's path handle; a new suggestion replaces the old one.</summary>
    internal Dictionary<ulong, List<string>> Suggested { get; } = [];

    /// <summary>What the action is bound to for the headset's profile, set when the set is attached.</summary>
    internal List<SimulatedBinding> Bindings { get; } = [];

    /// <summary>One state for all hands, then one for each of the action's own subaction paths.</summary>
    internal SimulatedActionState[] States { get; } = new SimulatedActionState[subactionPaths.Length + 1];

    /// <summary>The slot a subaction path asks for: 0 for none, or the path's place among the action's own plus one; false for another path.</summary>
    internal bool TryGetSlot(ulong subactionPath, out int slot)
    {
        slot = 0;
        if (subactionPath == XrConstants.NullPath)
            return true;
        var index = Array.IndexOf(SubactionPaths, subactionPath);
        slot = index + 1;
        return index >= 0;
    }

    /// <summary>
    /// Reads the inputs bound to the action into its states. An action that is not in an active set, or whose session has no focus, or
    /// that has nothing bound, reads inactive and unchanged. Allocates nothing.
    /// </summary>
    internal void Sync(bool reads, long time)
    {
        for (var slot = 0; slot < States.Length; slot++)
        {
            var before = States[slot];
            var after = new SimulatedActionState { ChangeTime = before.ChangeTime };
            if (reads)
                Read(slot, ref after);
            after.Changed = after.Active && Differs(before, after);
            if (after.Changed)
                after.ChangeTime = time;
            States[slot] = after;
        }
    }

    // Gives the strongest of the bound inputs: any press for a boolean, the biggest value for a float, the longest stick for two axes.
    private void Read(int slot, ref SimulatedActionState state)
    {
        foreach (var binding in Bindings)
        {
            if (binding.Input is not { } input || !binding.InSlot(slot) || !SimulatedRuntime.Current!.ControllerHeld(binding.Hand))
                continue;
            state.Active = true;
            state.Boolean |= input.Pressed;
            if (MathF.Abs(input.Value) > MathF.Abs(state.Float))
                state.Float = input.Value;
            if (input.Axes.LengthSquared() > state.Axes.LengthSquared())
                state.Axes = input.Axes;
        }
        // A pose action is active while it has a pose bound, and has nothing else to read.
        if (Kind == ActionType.PoseInput)
            foreach (var binding in Bindings)
                state.Active |= binding.Pose != HandPose.None && binding.InSlot(slot) && SimulatedRuntime.Current!.ControllerHeld(binding.Hand);
    }

    private bool Differs(SimulatedActionState before, SimulatedActionState after) => Kind switch
    {
        ActionType.BooleanInput => before.Boolean != after.Boolean,
        ActionType.FloatInput => before.Float != after.Float,
        ActionType.Vector2fInput => before.Axes != after.Axes,
        _ => false,
    };
}
