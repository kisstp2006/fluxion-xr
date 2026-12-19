// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Text;
using Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// A group of actions that a program switches on and off together, such as those of the menu and those of the game. Disposing it
/// disposes its actions first; the instance disposes the sets that are left when it is disposed itself. Disposing never throws.
/// </summary>
public sealed unsafe class XrActionSet : IDisposable
{
    private readonly List<IDisposable> children = [];
    private bool disposed;

    internal XrActionSet(XrInstance instance, ulong handle, string name)
    {
        Instance = instance;
        Handle = handle;
        Name = name;
    }

    public XrInstance Instance { get; }

    /// <summary>The name the runtime knows the set by: lower case ASCII, see <see cref="XrInstance.CreateActionSet"/>.</summary>
    public string Name { get; }

    internal ulong Handle { get; }

    /// <summary>The handle, for a call that takes it; throws <see cref="ObjectDisposedException"/> once the set is disposed.</summary>
    internal ulong LiveHandle
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return Handle;
        }
    }

    /// <summary>
    /// Makes an action. <paramref name="subactionPaths"/> are the hands the program wants to tell apart, such as the paths of
    /// <see cref="XrPaths.LeftHand"/> and <see cref="XrPaths.RightHand"/>; an action without them reads one state for any hand. Actions
    /// can be made until the set is attached to a session, and not after: the runtime then answers
    /// <see cref="XrResult.ErrorActionsetsAlreadyAttached"/>. Throws <see cref="ArgumentException"/> for a name that breaks the rules of
    /// names, naming the rule, before the runtime is asked.
    /// </summary>
    public XrAction CreateAction(string name, string localizedName, ActionType type, ReadOnlySpan<ulong> subactionPaths = default)
    {
        var setHandle = LiveHandle;
        var functions = Instance.Functions;
        ActionNames.ThrowIfInvalid(name, Limits.MaxActionNameSize, "an action name", nameof(name));
        ActionNames.ThrowIfInvalidLocalized(localizedName, Limits.MaxLocalizedActionNameSize, "an action's localized name", nameof(localizedName));

        var info = new ActionCreateInfo { Type = StructureType.ActionCreateInfo, ActionType = type, CountSubactionPaths = (uint)subactionPaths.Length };
        Utf8Text.Write(info.ActionName, Limits.MaxActionNameSize, name, nameof(name));
        Utf8Text.Write(info.LocalizedActionName, Limits.MaxLocalizedActionNameSize, localizedName, nameof(localizedName));
        ulong handle;
        fixed (ulong* paths = subactionPaths)
        {
            info.SubactionPaths = paths;
            XrException.ThrowIfFailed(functions.CreateAction(setHandle, &info, &handle), "xrCreateAction");
        }
        var action = new XrAction(this, handle, name, type);
        children.Add(action);
        return action;
    }

    /// <summary>Destroys the actions and then the set. Whatever the runtime answers, they are gone afterwards; disposing again does nothing.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        while (children.Count > 0)
        {
            var child = children[^1];
            children.RemoveAt(children.Count - 1);
            child.Dispose();
        }
        disposed = true;
        Instance.Functions.DestroyActionSet(Handle);
        Instance.Release(this);
    }

    internal void Release(IDisposable child) => children.Remove(child);
}

/// <summary>The rules for the names of action sets and actions, which are narrower than those of paths.</summary>
internal static class ActionNames
{
    private const string Characters = "lower case ASCII letters, digits, '-', '_' and '.'";

    /// <summary>Throws <see cref="ArgumentException"/> naming the rule when the name is empty, too long or uses a character that is not allowed.</summary>
    internal static void ThrowIfInvalid(string name, int capacity, string what, string parameter)
    {
        ArgumentNullException.ThrowIfNull(name, parameter);
        if (name.Length == 0)
            throw new ArgumentException($"{what} must not be empty: it must use {Characters}", parameter);
        ThrowIfOutOfSize(name, capacity, what, parameter);
        foreach (var character in name)
            if (!(character is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.'))
                throw new ArgumentException($"\"{name}\" is not {what}: it must use {Characters} only", parameter);
    }

    /// <summary>Throws <see cref="ArgumentException"/> naming the rule when the localized name is empty or too long; it may hold any text.</summary>
    internal static void ThrowIfInvalidLocalized(string name, int capacity, string what, string parameter)
    {
        ArgumentNullException.ThrowIfNull(name, parameter);
        ThrowIfOutOfSize(name, capacity, what, parameter);
    }

    private static void ThrowIfOutOfSize(string name, int capacity, string what, string parameter)
    {
        if (name.Length == 0)
            throw new ArgumentException($"{what} must not be empty", parameter);
        if (Encoding.UTF8.GetByteCount(name) >= capacity)
            throw new ArgumentException($"\"{name}\" is not {what}: it must not be longer than {capacity - 1} bytes in UTF-8", parameter);
    }
}
