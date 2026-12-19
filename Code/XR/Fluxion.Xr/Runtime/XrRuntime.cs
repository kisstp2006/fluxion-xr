// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Fluxion.Xr.Native;
using Microsoft.Win32;

namespace Fluxion.Xr;

/// <summary>
/// An OpenXR runtime that was found, loaded and negotiated with the way Khronos's loader does it, without that loader: from
/// <c>XR_RUNTIME_JSON</c> or the registry to the manifest, from the manifest to the library, and from the library to its
/// <c>xrGetInstanceProcAddr</c>.
/// </summary>
public sealed unsafe class XrRuntime
{
    private const string ManifestEnvironmentVariable = "XR_RUNTIME_JSON";
    private const string RegistryKeyPath = @"SOFTWARE\Khronos\OpenXR\1";
    private const string RegistryValueName = "ActiveRuntime";

    // The handshake's version of the loader interface, which a runtime must answer with, and the API versions the binding accepts.
    private const uint LoaderInterfaceVersion = NegotiationVersions.CurrentLoaderRuntimeVersion;
    private const ushort SupportedApiMajor = 1;

    private XrRuntime(string name, string? libraryPath, ulong apiVersion, nint getInstanceProcAddr)
    {
        Name = name;
        LibraryPath = libraryPath;
        ApiVersion = apiVersion;
        GetInstanceProcAddr = getInstanceProcAddr;
    }

    /// <summary>The manifest's <c>runtime.name</c>, or the library's file name when it gives none, or the name given for a runtime made in this process.</summary>
    public string Name { get; }

    /// <summary>The library the runtime was loaded from, or null for a runtime made in this process.</summary>
    public string? LibraryPath { get; }

    /// <summary>The API version negotiation agreed on.</summary>
    public ulong ApiVersion { get; }

    /// <summary>The runtime's <c>xrGetInstanceProcAddr</c>.</summary>
    public nint GetInstanceProcAddr { get; }

    /// <summary>
    /// Finds the active runtime, loads it and negotiates. Where that fails, <paramref name="why"/> says what and names the file at
    /// fault; nothing is thrown.
    /// </summary>
    public static bool TryLoad([NotNullWhen(true)] out XrRuntime? runtime, out string why)
    {
        runtime = null;
        try
        {
            if (!TryFindManifest(out var manifestPath, out why))
                return false;
            if (!RuntimeManifest.TryRead(manifestPath, out var manifest, out why))
                return false;
            if (!NativeLibrary.TryLoad(manifest.LibraryPath, out var library))
            {
                why = $"could not load {manifest.LibraryPath}, which the manifest {manifestPath} names";
                return false;
            }
            // A library that does not become the runtime is unloaded, so that nothing of it keeps running in the process.
            if (!NativeLibrary.TryGetExport(library, manifest.NegotiateFunction, out var negotiate))
            {
                NativeLibrary.Free(library);
                why = $"{manifest.LibraryPath}, which the manifest {manifestPath} names, has no {manifest.NegotiateFunction}";
                return false;
            }
            if (!TryNegotiate((delegate* unmanaged<NegotiateLoaderInfo*, NegotiateRuntimeRequest*, XrResult>)negotiate,
                              out var apiVersion, out var getInstanceProcAddr, out why))
            {
                NativeLibrary.Free(library);
                why = $"{manifest.LibraryPath} refused to negotiate: {why}";
                return false;
            }
            // The library stays loaded for the life of the process: the runtime's functions are called through it from now on.
            runtime = new XrRuntime(manifest.Name, manifest.LibraryPath, apiVersion, getInstanceProcAddr);
            why = "";
            return true;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            why = $"the OpenXR runtime could not be loaded: {exception.Message}";
            return false;
        }
    }

    /// <summary>The same as <see cref="TryLoad"/>, throwing <see cref="InvalidOperationException"/> with the reason where that answers false.</summary>
    public static XrRuntime Load() => TryLoad(out var runtime, out var why) ? runtime : throw new InvalidOperationException(why);

    /// <summary>A runtime made in this process, such as the simulated one, from its <c>xrGetInstanceProcAddr</c>.</summary>
    public static XrRuntime FromGetInstanceProcAddr(nint getInstanceProcAddr, string name, ulong apiVersion)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(getInstanceProcAddr, 0);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new XrRuntime(name, null, apiVersion, getInstanceProcAddr);
    }

    /// <summary>
    /// Sends the loader's side of the handshake to <paramref name="negotiate"/> and checks the runtime's answer: interface version 1,
    /// an API version of major 1 and a function to get the rest from.
    /// </summary>
    internal static bool TryNegotiate(delegate* unmanaged<NegotiateLoaderInfo*, NegotiateRuntimeRequest*, XrResult> negotiate,
                                      out ulong apiVersion, out nint getInstanceProcAddr, out string why)
    {
        apiVersion = 0;
        getInstanceProcAddr = 0;

        var loaderInfo = new NegotiateLoaderInfo
        {
            StructType = LoaderInterfaceStructs.LoaderInfo,
            StructVersion = NegotiationVersions.LoaderInfoStructVersion,
            StructSize = (nuint)sizeof(NegotiateLoaderInfo),
            MinInterfaceVersion = LoaderInterfaceVersion,
            MaxInterfaceVersion = LoaderInterfaceVersion,
            MinApiVersion = XrVersion.Make(1, 0, 0),
            MaxApiVersion = XrVersion.Make(1, 0x3ff, 0xfff),
        };
        var request = new NegotiateRuntimeRequest
        {
            StructType = LoaderInterfaceStructs.RuntimeRequest,
            StructVersion = NegotiationVersions.RuntimeInfoStructVersion,
            StructSize = (nuint)sizeof(NegotiateRuntimeRequest),
        };

        var result = negotiate(&loaderInfo, &request);
        if (result != XrResult.Success)
        {
            why = $"xrNegotiateLoaderRuntimeInterface returned {result}";
            return false;
        }
        if (request.RuntimeInterfaceVersion != LoaderInterfaceVersion)
        {
            why = $"the runtime chose interface version {request.RuntimeInterfaceVersion}, and only version {LoaderInterfaceVersion} is supported";
            return false;
        }
        var major = XrVersion.Major(request.RuntimeApiVersion);
        if (major != SupportedApiMajor)
        {
            why = $"the runtime chose API major version {major} ({major}.{XrVersion.Minor(request.RuntimeApiVersion)}.{XrVersion.Patch(request.RuntimeApiVersion)}), and only major version {SupportedApiMajor} is supported";
            return false;
        }
        if (request.GetInstanceProcAddr == 0)
        {
            why = "the runtime gave no xrGetInstanceProcAddr";
            return false;
        }

        apiVersion = request.RuntimeApiVersion;
        getInstanceProcAddr = request.GetInstanceProcAddr;
        why = "";
        return true;
    }

    // XR_RUNTIME_JSON when it is set, otherwise the registry's active runtime, read in the 64-bit view whatever this process is.
    private static bool TryFindManifest([NotNullWhen(true)] out string? manifestPath, out string why)
    {
        manifestPath = Environment.GetEnvironmentVariable(ManifestEnvironmentVariable);
        if (!string.IsNullOrEmpty(manifestPath))
        {
            why = "";
            return true;
        }

        manifestPath = OperatingSystem.IsWindows() ? ReadActiveRuntime() : null;
        if (string.IsNullOrEmpty(manifestPath))
        {
            why = $"no OpenXR runtime: {ManifestEnvironmentVariable} is not set and HKLM\\{RegistryKeyPath} has no {RegistryValueName} value";
            return false;
        }
        why = "";
        return true;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static string? ReadActiveRuntime()
    {
        using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = localMachine.OpenSubKey(RegistryKeyPath);
        return key?.GetValue(RegistryValueName) as string;
    }
}
