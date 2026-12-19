// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr.Tests;

/// <summary>The runtime installed on this machine, which may have no headset connected.</summary>
internal static class RealRuntimeTest
{
    public static void TheInstalledRuntimeMakesAnInstance()
    {
        if (!XrRuntime.TryLoad(out var runtime, out var why))
            Test.Skip($"no OpenXR runtime can be loaded here: {why}");

        XrInstance instance;
        try
        {
            instance = XrInstance.Create(runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12] });
        }
        catch (XrException refused) when (refused.Result == XrResult.ErrorRuntimeUnavailable)
        {
            Test.Skip($"the runtime {runtime.Name} is not available: {refused.Message}");
            return;
        }

        using (instance)
        {
            Test.Bool(!string.IsNullOrEmpty(instance.RuntimeName));
            var hasSystem = instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out var result);
            if (hasSystem)
            {
                Test.Bool(result == XrResult.Success);
                Test.Bool(system != null && system.Views.Length == 2);
                Test.Note($"{instance.RuntimeName} {XrVersion.Major(instance.RuntimeVersion)}.{XrVersion.Minor(instance.RuntimeVersion)}.{XrVersion.Patch(instance.RuntimeVersion)}: system \"{system!.Name}\", {system.Views[0].RecommendedWidth}x{system.Views[0].RecommendedHeight} per eye, D3D12 {(instance.Has(XrExtensions.D3D12) ? "enabled" : "not offered")}");
            }
            else
            {
                Test.Bool(result == XrResult.ErrorFormFactorUnavailable);
                Test.Note($"{instance.RuntimeName}: no headset system ({result}), D3D12 {(instance.Has(XrExtensions.D3D12) ? "enabled" : "not offered")}");
            }
        }
    }
}
