// SPDX-License-Identifier: MIT OR Apache-2.0
// Draws a colour into each eye of a headset, real or simulated, through Fluxion RHI, and says what the runtime offered and how the frames
// went. Usage: xrcheck [--seconds N] [--simulated]. Exit code 0: every frame ended; 1: something failed; 2: no headset to draw into.
namespace Fluxion.Xr.Check;

internal static class Program
{
    private const int DefaultSeconds = 10;

    private static int Main(string[] arguments)
    {
        var seconds = DefaultSeconds;
        var simulated = false;
        for (var index = 0; index < arguments.Length; index++)
        {
            switch (arguments[index])
            {
                case "--simulated":
                    simulated = true;
                    break;
                case "--seconds" when index + 1 < arguments.Length && int.TryParse(arguments[index + 1], out var value) && value > 0:
                    seconds = value;
                    index++;
                    break;
                default:
                    Console.Error.WriteLine($"Unknown or incomplete argument \"{arguments[index]}\". Usage: xrcheck [--seconds N] [--simulated]");
                    return HeadsetCheck.Failed;
            }
        }

        try
        {
            return new HeadsetCheck(seconds, simulated).Run();
        }
        catch (Exception exception)
        {
            Console.WriteLine($"FAILED: {exception.GetType().Name}: {exception.Message}");
            return HeadsetCheck.Failed;
        }
    }
}
