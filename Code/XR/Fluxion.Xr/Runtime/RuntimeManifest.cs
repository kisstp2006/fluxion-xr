// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Fluxion.Xr;

/// <summary>What a runtime's JSON manifest says: the runtime's name, the library to load and the function that negotiates.</summary>
internal sealed record RuntimeManifest(string Name, string LibraryPath, string NegotiateFunction)
{
    private const string DefaultNegotiateFunction = "xrNegotiateLoaderRuntimeInterface";
    private const ushort SupportedFileFormatMajor = 1;

    /// <summary>Reads the manifest at <paramref name="jsonPath"/>. On a refusal <paramref name="why"/> names the file and the problem, and nothing is thrown.</summary>
    internal static bool TryRead(string jsonPath, [NotNullWhen(true)] out RuntimeManifest? manifest, out string why)
    {
        manifest = null;
        string text;
        try
        {
            text = File.ReadAllText(jsonPath);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            why = $"{jsonPath}: not found";
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            why = $"{jsonPath}: cannot be read ({exception.Message})";
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return TryReadDocument(jsonPath, document.RootElement, out manifest, out why);
        }
        catch (JsonException)
        {
            why = $"{jsonPath}: not JSON";
            return false;
        }
    }

    private static bool TryReadDocument(string jsonPath, JsonElement root, out RuntimeManifest? manifest, out string why)
    {
        manifest = null;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("file_format_version", out var formatElement)
            && formatElement.ValueKind == JsonValueKind.String)
        {
            var format = formatElement.GetString()!;
            if (!Version.TryParse(format, out var parsed) || parsed.Major != SupportedFileFormatMajor)
            {
                why = $"{jsonPath}: file format {format} is not supported";
                return false;
            }
        }

        var runtime = Property(root, "runtime");
        var library = Property(runtime, "library_path");
        if (library?.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(library.Value.GetString()))
        {
            why = $"{jsonPath}: no runtime.library_path";
            return false;
        }

        // A relative library is relative to the manifest, not to the working directory.
        var libraryPath = Path.GetFullPath(library.Value.GetString()!, Path.GetDirectoryName(Path.GetFullPath(jsonPath))!);
        var name = Property(runtime, "name") is { ValueKind: JsonValueKind.String } nameElement && nameElement.GetString() is { Length: > 0 } given
            ? given
            : Path.GetFileName(libraryPath);
        var negotiate = Property(Property(root, "functions"), DefaultNegotiateFunction) is { ValueKind: JsonValueKind.String } renamed
            && renamed.GetString() is { Length: > 0 } renamedFunction
            ? renamedFunction
            : DefaultNegotiateFunction;

        manifest = new RuntimeManifest(name, libraryPath, negotiate);
        why = "";
        return true;
    }

    // The member of an object, or null when the element is not an object or lacks it.
    private static JsonElement? Property(JsonElement? element, string name)
        => element is { ValueKind: JsonValueKind.Object } object_ && object_.TryGetProperty(name, out var value) ? value : null;
}
