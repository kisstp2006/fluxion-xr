// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Text;

namespace Fluxion.Xr;

/// <summary>Text in the fixed byte buffers of the native structures: UTF-8 with a terminating zero.</summary>
internal static unsafe class Utf8Text
{
    /// <summary>The text up to the first zero, or the whole buffer when it holds none.</summary>
    internal static string Read(byte* buffer, int capacity)
    {
        var length = 0;
        while (length < capacity && buffer[length] != 0)
            length++;
        return Encoding.UTF8.GetString(buffer, length);
    }

    /// <summary>Writes the text and its terminating zero; text that does not fit is refused, not cut.</summary>
    internal static void Write(byte* buffer, int capacity, string text, string what)
    {
        var length = Encoding.UTF8.GetByteCount(text);
        if (length >= capacity)
            throw new ArgumentException($"{what} \"{text}\" is {length} bytes in UTF-8, and at most {capacity - 1} fit", what);
        Encoding.UTF8.GetBytes(text, new Span<byte>(buffer, length));
        buffer[length] = 0;
    }
}
