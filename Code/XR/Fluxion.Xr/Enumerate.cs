// SPDX-License-Identifier: MIT OR Apache-2.0
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>The two-call idiom of OpenXR: ask how many there are, then ask for them.</summary>
internal static unsafe class Enumerate
{
    /// <summary>One call of an enumerating function: a capacity of zero asks only for the count.</summary>
    internal delegate XrResult Call<T>(uint capacity, uint* count, T* items) where T : unmanaged;

    /// <summary>
    /// All the items of an enumeration. When the count grows between the two calls the runtime answers
    /// <see cref="XrResult.ErrorSizeInsufficient"/> together with the new count, and the second call is made once more.
    /// </summary>
    /// <param name="name">The function's name, for the exception.</param>
    /// <param name="type">The structure type each item must carry before the call, or null for items that are plain values.</param>
    internal static T[] Items<T>(string name, Native.StructureType? type, Call<T> call) where T : unmanaged
    {
        uint count = 0;
        XrException.ThrowIfFailed(call(0, &count, null), name);

        for (var attempt = 0; ; attempt++)
        {
            var items = new T[count];
            if (type is { } structureType)
                foreach (ref var item in items.AsSpan())
                    fixed (T* start = &item)
                        *(Native.StructureType*)start = structureType;

            var capacity = count;
            uint written = 0;
            XrResult result;
            fixed (T* start = items)
                result = call(capacity, &written, start);
            if (result == XrResult.ErrorSizeInsufficient && attempt == 0)
            {
                count = written;
                continue;
            }
            XrException.ThrowIfFailed(result, name);
            return written == items.Length ? items : items[..(int)written];
        }
    }
}
