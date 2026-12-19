// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.CompilerServices;

namespace Fluxion.Xr.Tests;

/// <summary>The checks of the tests: each failure is printed with the check and where it is, and counted.</summary>
internal static class Test
{
    public static int Checks { get; private set; }
    public static int Failures { get; private set; }
    public static int Skips { get; private set; }

    /// <summary>Set by <c>--layout &lt;file&gt;</c>: the file the layout test reads.</summary>
    public static string? LayoutFile { get; set; }

    public static void Bool(bool condition, [CallerArgumentExpression(nameof(condition))] string expression = "",
                            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Check(condition, expression, file, line);

    public static void Int(long actual, long expected, [CallerArgumentExpression(nameof(actual))] string expression = "",
                           [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Check(actual == expected, $"{expression} is {actual}, not {expected}", file, line);

    public static void String(string? actual, string? expected, [CallerArgumentExpression(nameof(actual))] string expression = "",
                              [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Check(actual == expected, $"{expression} is \"{actual}\", not \"{expected}\"", file, line);

    /// <summary>A text that must hold <paramref name="part"/>; the whole text is printed when it does not.</summary>
    public static void Contains(string? actual, string part, [CallerArgumentExpression(nameof(actual))] string expression = "",
                                [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Check(actual != null && actual.Contains(part, StringComparison.Ordinal), $"{expression} is \"{actual}\", which lacks \"{part}\"", file, line);

    /// <summary>A value measured on the way, printed, never failed.</summary>
    public static void Note(string measured) => Console.WriteLine($"  {measured}");

    public static void Fail(string message, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => Check(false, message, file, line);

    /// <summary>Ends the running test as skipped, with the reason printed.</summary>
    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    public static void Skip(string why) => throw new SkipException(why);

    public static void CountSkip() => Skips++;

    private static void Check(bool condition, string what, string file, int line)
    {
        Checks++;
        if (condition)
            return;
        Failures++;
        Console.WriteLine($"  {Path.GetFileName(file)}:{line}: {what}");
    }
}

/// <summary>Thrown by <see cref="Test.Skip"/>; the runner counts it as a skip, not a failure.</summary>
internal sealed class SkipException(string why) : Exception(why);
