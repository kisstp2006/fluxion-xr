// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fluxion.Xr.Native;
using Microsoft.Win32;

namespace Fluxion.Xr.Tests;

/// <summary>Finding the runtime's manifest, loading its library and negotiating with it, none of which needs a headset.</summary>
internal static unsafe class RuntimeTest
{
    private const string EnvironmentVariable = "XR_RUNTIME_JSON";
    private const string DefaultNegotiateFunction = "xrNegotiateLoaderRuntimeInterface";

    // What the fake runtimes below find in the loader's request, and what they answer with.
    private static string? loaderInfoProblem;
    private static readonly ulong FakeApiVersion = XrVersion.Make(1, 0, 34);

    public static void ManifestNamesTheLibrary()
    {
        var folder = NewFolder();

        var relative = WriteManifest(folder, "relative.json", """{"file_format_version":"1.0.0","runtime":{"name":"Relative","library_path":"bin/runtime.dll"}}""");
        Test.Bool(RuntimeManifest.TryRead(relative, out var manifest, out var why), why);
        Test.String(manifest?.Name, "Relative");
        Test.String(manifest?.LibraryPath, Path.GetFullPath(Path.Combine(folder, "bin", "runtime.dll")));
        Test.String(manifest?.NegotiateFunction, DefaultNegotiateFunction);

        var absoluteLibrary = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        var absolute = WriteManifest(folder, "absolute.json", $$$"""{"file_format_version":"1.0.0","runtime":{"library_path":"{{{Escape(absoluteLibrary)}}}"}}""");
        Test.Bool(RuntimeManifest.TryRead(absolute, out manifest, out why), why);
        Test.String(manifest?.LibraryPath, absoluteLibrary);
        Test.String(manifest?.Name, "kernel32.dll");

        var renamed = WriteManifest(folder, "renamed.json",
            """{"file_format_version":"1.0.0","runtime":{"name":"Renamed","library_path":"runtime.dll"},"functions":{"xrNegotiateLoaderRuntimeInterface":"CustomNegotiate"}}""");
        Test.Bool(RuntimeManifest.TryRead(renamed, out manifest, out why), why);
        Test.String(manifest?.NegotiateFunction, "CustomNegotiate");
    }

    public static void ManifestRefusals()
    {
        var folder = NewFolder();
        var missing = Path.Combine(folder, "missing.json");
        Test.Bool(!RuntimeManifest.TryRead(missing, out _, out var why));
        Test.Contains(why, missing);
        Test.Contains(why, "not found");

        var notJson = WriteManifest(folder, "text.json", "this is not json");
        Test.Bool(!RuntimeManifest.TryRead(notJson, out _, out why));
        Test.Contains(why, notJson);
        Test.Contains(why, "not JSON");

        var noLibrary = WriteManifest(folder, "nolibrary.json", """{"file_format_version":"1.0.0","runtime":{"name":"Nothing"}}""");
        Test.Bool(!RuntimeManifest.TryRead(noLibrary, out _, out why));
        Test.Contains(why, noLibrary);
        Test.Contains(why, "no runtime.library_path");

        var newer = WriteManifest(folder, "newer.json", """{"file_format_version":"2.0.0","runtime":{"library_path":"runtime.dll"}}""");
        Test.Bool(!RuntimeManifest.TryRead(newer, out _, out why));
        Test.Contains(why, newer);
        Test.Contains(why, "file format 2.0.0");
    }

    public static void EnvironmentWins()
    {
        var folder = NewFolder();
        var manifestPath = WriteManifest(folder, "environment.json", """{"file_format_version":"1.0.0","runtime":{"library_path":"does-not-exist.dll"}}""");
        var before = Environment.GetEnvironmentVariable(EnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, manifestPath);
            Test.Bool(!XrRuntime.TryLoad(out var runtime, out var why));
            Test.Bool(runtime == null);
            Test.Contains(why, manifestPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, before);
        }
    }

    public static void AMissingLibraryIsAReason()
    {
        var folder = NewFolder();
        var before = Environment.GetEnvironmentVariable(EnvironmentVariable);
        try
        {
            var missing = WriteManifest(folder, "missing.json", """{"file_format_version":"1.0.0","runtime":{"library_path":"does-not-exist.dll"}}""");
            Environment.SetEnvironmentVariable(EnvironmentVariable, missing);
            Test.Bool(!XrRuntime.TryLoad(out _, out var why));
            Test.Contains(why, "could not load");
            Test.Contains(why, Path.Combine(folder, "does-not-exist.dll"));

            var kernel32 = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
            var noExport = WriteManifest(folder, "noexport.json", $$$"""{"file_format_version":"1.0.0","runtime":{"library_path":"{{{Escape(kernel32)}}}"}}""");
            Environment.SetEnvironmentVariable(EnvironmentVariable, noExport);
            Test.Bool(!XrRuntime.TryLoad(out _, out why));
            Test.Contains(why, "has no xrNegotiateLoaderRuntimeInterface");
            Test.Contains(why, kernel32);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, before);
        }
    }

    public static void NegotiationAcceptsVersionOne()
    {
        loaderInfoProblem = null;
        Test.Bool(XrRuntime.TryNegotiate(&AcceptVersionOne, out var apiVersion, out var getInstanceProcAddr, out var why), why);
        Test.String(loaderInfoProblem, null);
        Test.Int((long)apiVersion, (long)FakeApiVersion);
        Test.Int(XrVersion.Minor(apiVersion), 0);
        Test.Int((long)XrVersion.Patch(apiVersion), 34);
        Test.Int(getInstanceProcAddr, 0x1000);
    }

    public static void NegotiationRefusals()
    {
        Test.Bool(!XrRuntime.TryNegotiate(&Fail, out _, out _, out var why));
        Test.Contains(why, "ErrorInitializationFailed");

        Test.Bool(!XrRuntime.TryNegotiate(&InterfaceTwo, out _, out _, out why));
        Test.Contains(why, "interface version 2");

        Test.Bool(!XrRuntime.TryNegotiate(&ApiMajorTwo, out _, out _, out why));
        Test.Contains(why, "API major version 2");

        Test.Bool(!XrRuntime.TryNegotiate(&NullPointer, out _, out _, out why));
        Test.Contains(why, "no xrGetInstanceProcAddr");
    }

    public static void TheInstalledRuntimeNegotiates()
    {
        if (!OperatingSystem.IsWindows() || !HasRegisteredRuntime())
            Test.Skip("no OpenXR runtime installed");
        Test.Bool(XrRuntime.TryLoad(out var runtime, out var why), why);
        if (runtime == null)
            return;
        Test.Bool(runtime.Name.Length != 0);
        Test.Bool(runtime.GetInstanceProcAddr != 0);
        Test.Int(XrVersion.Major(runtime.ApiVersion), 1);
        Test.Note($"negotiated runtime \"{runtime.Name}\" ({runtime.LibraryPath}), OpenXR {XrVersion.Major(runtime.ApiVersion)}.{XrVersion.Minor(runtime.ApiVersion)}.{XrVersion.Patch(runtime.ApiVersion)}");
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static bool HasRegisteredRuntime()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EnvironmentVariable)))
            return true;
        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = baseKey.OpenSubKey(@"SOFTWARE\Khronos\OpenXR\1");
        return key?.GetValue("ActiveRuntime") is string;
    }

    // A fresh folder for each test, so that tests never see each other's manifests.
    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "fluxion-xr-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string WriteManifest(string folder, string fileName, string json)
    {
        var path = Path.Combine(folder, fileName);
        File.WriteAllText(path, json);
        return path;
    }

    // A path as a JSON string holds it.
    private static string Escape(string path) => path.Replace("\\", "\\\\");

    // Checks what the loader sends, as a runtime would read it, and answers with version 1 of everything.
    [UnmanagedCallersOnly]
    private static XrResult AcceptVersionOne(NegotiateLoaderInfo* loaderInfo, NegotiateRuntimeRequest* runtimeRequest)
    {
        var problems = new List<string>();
        void Expect(bool condition, string what)
        {
            if (!condition)
                problems.Add(what);
        }
        Expect(loaderInfo->StructType == LoaderInterfaceStructs.LoaderInfo, "loader info type");
        Expect(loaderInfo->StructVersion == 1, "loader info version");
        Expect(loaderInfo->StructSize == (nuint)sizeof(NegotiateLoaderInfo), "loader info size");
        Expect(loaderInfo->MinInterfaceVersion == 1 && loaderInfo->MaxInterfaceVersion == 1, "interface versions");
        Expect(loaderInfo->MinApiVersion == XrVersion.Make(1, 0, 0), "minimum API version");
        Expect(loaderInfo->MaxApiVersion == XrVersion.Make(1, 0x3ff, 0xfff), "maximum API version");
        Expect(runtimeRequest->StructType == LoaderInterfaceStructs.RuntimeRequest, "runtime request type");
        Expect(runtimeRequest->StructVersion == 1, "runtime request version");
        Expect(runtimeRequest->StructSize == (nuint)sizeof(NegotiateRuntimeRequest), "runtime request size");
        if (problems.Count != 0)
        {
            loaderInfoProblem = string.Join(", ", problems);
            return XrResult.ErrorInitializationFailed;
        }
        runtimeRequest->RuntimeInterfaceVersion = 1;
        runtimeRequest->RuntimeApiVersion = FakeApiVersion;
        runtimeRequest->GetInstanceProcAddr = 0x1000;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult Fail(NegotiateLoaderInfo* loaderInfo, NegotiateRuntimeRequest* runtimeRequest) => XrResult.ErrorInitializationFailed;

    [UnmanagedCallersOnly]
    private static XrResult InterfaceTwo(NegotiateLoaderInfo* loaderInfo, NegotiateRuntimeRequest* runtimeRequest)
        => Answer(runtimeRequest, 2, FakeApiVersion, 0x1000);

    [UnmanagedCallersOnly]
    private static XrResult ApiMajorTwo(NegotiateLoaderInfo* loaderInfo, NegotiateRuntimeRequest* runtimeRequest)
        => Answer(runtimeRequest, 1, XrVersion.Make(2, 0, 0), 0x1000);

    [UnmanagedCallersOnly]
    private static XrResult NullPointer(NegotiateLoaderInfo* loaderInfo, NegotiateRuntimeRequest* runtimeRequest)
        => Answer(runtimeRequest, 1, FakeApiVersion, 0);

    private static XrResult Answer(NegotiateRuntimeRequest* runtimeRequest, uint interfaceVersion, ulong apiVersion, nint getInstanceProcAddr)
    {
        runtimeRequest->RuntimeInterfaceVersion = interfaceVersion;
        runtimeRequest->RuntimeApiVersion = apiVersion;
        runtimeRequest->GetInstanceProcAddr = getInstanceProcAddr;
        return XrResult.Success;
    }
}
