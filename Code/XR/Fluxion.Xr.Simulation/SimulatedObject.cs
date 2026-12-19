// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>Anything the simulated runtime hands a handle out for: instances now, and later sessions, swapchains, spaces and actions.</summary>
internal abstract class SimulatedObject(ObjectType type)
{
    internal ObjectType Type { get; } = type;

    /// <summary>The handle the application holds; set when the object goes into the <see cref="HandleTable"/>.</summary>
    internal ulong Handle { get; set; }
}

/// <summary>
/// The handles of every simulated object. A handle is a slot number in its low 32 bits, counted from one so that zero stays the null
/// handle, and in its high 32 bits a number no other handle of the process has had, so that the handle of a destroyed object, or one
/// of an earlier simulated runtime, does not find the next object in its slot. Looking a handle up is an array access.
/// </summary>
internal sealed class HandleTable
{
    private const int SlotBits = 32;
    private const int FirstCapacity = 16;

    // Shared by every table of the process, so that a handle that outlived its simulator names nothing in the next one.
    private static uint generation;

    private SimulatedObject?[] objects = new SimulatedObject?[FirstCapacity];
    private readonly Stack<int> freeSlots = new();
    private int used;

    internal ulong Add(SimulatedObject item)
    {
        int slot;
        if (!freeSlots.TryPop(out slot))
        {
            slot = used++;
            if (slot == objects.Length)
            {
                Array.Resize(ref objects, slot * 2);
            }
        }
        objects[slot] = item;
        // The generation is never 0: a handle with only a slot would be easy to guess and is no handle of this table.
        var number = Interlocked.Increment(ref generation);
        if (number == 0)
            number = Interlocked.Increment(ref generation);
        item.Handle = (ulong)number << SlotBits | (uint)(slot + 1);
        return item.Handle;
    }

    /// <summary>The object of the given kind that the handle stands for, or null for a null, stale or foreign handle.</summary>
    internal T? Find<T>(ulong handle) where T : SimulatedObject
    {
        var slot = (int)(uint)handle - 1;
        if ((uint)slot >= (uint)used || objects[slot] is not { } item || item.Handle != handle)
            return null;
        return item as T;
    }

    internal void Remove(SimulatedObject item)
    {
        var slot = (int)(uint)item.Handle - 1;
        if ((uint)slot >= (uint)used || objects[slot] != item)
            return;
        objects[slot] = null;
        freeSlots.Push(slot);
    }

    /// <summary>Every live object of the kind. Walking it allocates nothing.</summary>
    internal Live<T> All<T>() where T : SimulatedObject => new(objects, used);

    /// <summary>The objects of one kind in a table, as something a <c>foreach</c> walks with a struct enumerator.</summary>
    internal readonly struct Live<T>(SimulatedObject?[] objects, int used) : IEnumerable<T> where T : SimulatedObject
    {
        public Enumerator GetEnumerator() => new(objects, used);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        internal struct Enumerator(SimulatedObject?[] objects, int used) : IEnumerator<T>
        {
            private int slot = -1;

            public T Current { get; private set; } = null!;

            object System.Collections.IEnumerator.Current => Current;

            public bool MoveNext()
            {
                while (++slot < used)
                {
                    if (objects[slot] is T item)
                    {
                        Current = item;
                        return true;
                    }
                }
                return false;
            }

            public void Reset() => slot = -1;

            public void Dispose()
            {
            }
        }
    }

    internal void Clear()
    {
        Array.Clear(objects);
        freeSlots.Clear();
        used = 0;
    }
}
