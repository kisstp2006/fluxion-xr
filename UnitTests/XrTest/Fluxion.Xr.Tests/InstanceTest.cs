// SPDX-License-Identifier: BSD-3-Clause
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fluxion.Xr.Simulation;

namespace Fluxion.Xr.Tests;

/// <summary>Instances, systems, paths and events, against the simulated runtime.</summary>
internal static unsafe class InstanceTest
{
    private const ulong SimulatedAdapterLuid = 0x0000_0001_0000_2A2A;
    private const string NotOffered = "XR_EXT_not_real";
    private const string AddedLate = "XR_EXT_added_late";
    private const nint VulkanCreateInfo = 0x1000;
    private const nint VulkanAllocator = 0x2000;
    private const nint FakeVulkanInstance = 0x3000;
    private const nint FakeVulkanPhysicalDevice = 0x4000;
    private const nint FakeVulkanDevice = 0x5000;

    private static readonly SimulatedHeadset Headset = new("Test Headset", 1832, 1920, 2064, 2208,
        new Fovf { AngleLeft = -0.9f, AngleRight = 0.8f, AngleUp = 0.9f, AngleDown = -1.0f },
        new Fovf { AngleLeft = -0.8f, AngleRight = 0.9f, AngleUp = 0.9f, AngleDown = -1.0f },
        0.063f, [72f, 90f], XrPaths.OculusTouch);

    // What the fake Vulkan functions were called with.
    private static nint seenInstanceCreateInfo;
    private static nint seenInstanceAllocator;
    private static nint seenDeviceCreateInfo;
    private static nint seenPhysicalDevice;

    public static void AnInstanceTakesTheExtensionsOffered()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12, XrExtensions.Depth, NotOffered] });
        Test.Bool(instance.Has(XrExtensions.D3D12));
        Test.Bool(instance.Has(XrExtensions.Depth));
        Test.Bool(!instance.Has(NotOffered));
        Test.Bool(!instance.Has(XrExtensions.Vulkan2));
        Test.Int(instance.Extensions.Count, 2);
        Test.Bool(!string.IsNullOrEmpty(instance.RuntimeName));

        var refused = Catch<XrException>(() => XrInstance.Create(simulated.Runtime, new InstanceOptions { RequiredExtensions = [NotOffered] }));
        Test.Bool(refused != null);
        Test.Bool(refused?.Result == XrResult.ErrorExtensionNotPresent);
        Test.Contains(refused?.Message, "xrCreateInstance");
    }

    public static void TheSystemDescribesTheHeadset()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions());
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out var result));
        Test.Bool(result == XrResult.Success);
        Test.String(system?.Name, Headset.Name);
        Test.Bool(system?.Instance == instance);
        Test.Bool(system?.Id != XrConstants.NullSystemId);
        Test.Bool(system?.OrientationTracking == true);
        Test.Bool(system?.PositionTracking == true);
        Test.Int(system?.MaxSwapchainWidth ?? 0, Headset.MaxWidth);
        Test.Int(system?.MaxSwapchainHeight ?? 0, Headset.MaxHeight);
        Test.Bool(system?.MaxLayerCount > 0);
        Test.Int(system?.Views.Length ?? 0, 2);
        for (var eye = 0; eye < 2; eye++)
        {
            var view = system!.Views[eye];
            Test.Int(view.RecommendedWidth, Headset.RecommendedWidth);
            Test.Int(view.RecommendedHeight, Headset.RecommendedHeight);
            Test.Int(view.MaxWidth, Headset.MaxWidth);
            Test.Int(view.MaxHeight, Headset.MaxHeight);
            Test.Bool(view.RecommendedSamples >= 1 && view.MaxSamples >= view.RecommendedSamples);
        }
        Test.Int(system?.BlendModes.Length ?? 0, 1);
        Test.Bool(system?.BlendModes[0] == EnvironmentBlendMode.Opaque);
    }

    public static void NoHeadsetIsAnAnswer()
    {
        using var simulated = new SimulatedRuntime(Headset) { HeadsetConnected = false };
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions());
        XrSystem? system = null;
        var result = XrResult.Success;
        var thrown = Catch<Exception>(() => instance.TryGetSystem(FormFactor.HeadMountedDisplay, out system, out result));
        Test.Bool(thrown == null);
        Test.Bool(system == null);
        Test.Bool(result == XrResult.ErrorFormFactorUnavailable);

        simulated.HeadsetConnected = true;
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out system, out result));
    }

    public static void RequirementsNameTheCard()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12] });
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
        var requirements = system!.D3D12Requirements();
        Test.Bool(requirements.AdapterLuid == SimulatedAdapterLuid);
        Test.Bool(requirements.MinFeatureLevel != 0);

        var d3d11 = Catch<InvalidOperationException>(() => system.D3D11Requirements());
        Test.Bool(d3d11 != null);
        Test.Contains(d3d11?.Message, XrExtensions.D3D11);
        var vulkan = Catch<InvalidOperationException>(() => system.VulkanRequirements());
        Test.Contains(vulkan?.Message, XrExtensions.Vulkan2);

        using var withAll = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D11, XrExtensions.Vulkan2] });
        Test.Bool(withAll.TryGetSystem(FormFactor.HeadMountedDisplay, out var fullSystem, out _));
        Test.Bool(fullSystem!.D3D11Requirements().AdapterLuid == SimulatedAdapterLuid);
        var vulkanRequirements = fullSystem.VulkanRequirements();
        Test.Bool(vulkanRequirements.MinApiVersion != 0 && vulkanRequirements.MaxApiVersion >= vulkanRequirements.MinApiVersion);
    }

    public static void VulkanGoesThroughTheRuntime()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.Vulkan2] });
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
        seenInstanceCreateInfo = seenInstanceAllocator = seenDeviceCreateInfo = seenPhysicalDevice = 0;

        var vulkanResult = system!.CreateVulkanInstance((nint)(delegate* unmanaged<nint, byte*, nint>)&FakeGetInstanceProcAddr,
                                                        VulkanCreateInfo, VulkanAllocator, out var vulkanInstance);
        Test.Int(vulkanResult, 0);
        Test.Bool(vulkanInstance == FakeVulkanInstance);
        Test.Bool(seenInstanceCreateInfo == VulkanCreateInfo);
        Test.Bool(seenInstanceAllocator == VulkanAllocator);

        var physicalDevice = system.VulkanPhysicalDevice(vulkanInstance);
        Test.Bool(physicalDevice != 0);

        vulkanResult = system.CreateVulkanDevice((nint)(delegate* unmanaged<nint, byte*, nint>)&FakeGetInstanceProcAddr,
                                                 physicalDevice, VulkanCreateInfo, VulkanAllocator, out var vulkanDevice);
        Test.Int(vulkanResult, 0);
        Test.Bool(vulkanDevice == FakeVulkanDevice);
        Test.Bool(seenPhysicalDevice == physicalDevice);
        Test.Bool(seenDeviceCreateInfo == VulkanCreateInfo);
    }

    public static void PathsAreChecked()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions());
        var left = instance.StringToPath(XrPaths.LeftHand);
        Test.Bool(left != XrConstants.NullPath);
        Test.String(instance.PathToString(left), XrPaths.LeftHand);
        Test.Bool(instance.StringToPath(XrPaths.LeftHand) == left);
        Test.Bool(instance.StringToPath(XrPaths.RightHand) != left);
        Test.String(instance.PathToString(instance.StringToPath(XrPaths.MetaTouchPlus)), XrPaths.MetaTouchPlus);

        ExpectPathRefused(instance, "user/hand", "start with");
        ExpectPathRefused(instance, "/user/hand/", "end with");
        ExpectPathRefused(instance, "/User", "lower case");
        ExpectPathRefused(instance, "/usér", "ASCII");
        ExpectPathRefused(instance, "/user//hand", "empty");
        ExpectPathRefused(instance, "/" + new string('a', 300), "long");
        ExpectPathRefused(instance, "", "start with");
    }

    public static void EnumerationRetriesWhenTheCountGrows()
    {
        using var simulated = new SimulatedRuntime(Headset);
        simulated.AddExtensionAfterNextCount(AddedLate);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.Depth, AddedLate] });
        Test.Bool(instance.Has(XrExtensions.Depth));
        Test.Bool(instance.Has(AddedLate));
    }

    public static void EventsComeInOrder()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions());
        Test.Bool(!instance.PollEvent(out _));

        simulated.QueueEventsLost(3);
        simulated.QueueEventsLost(5);
        Test.Bool(instance.PollEvent(out var first));
        Test.Bool(first.Kind == XrEventKind.EventsLost);
        Test.Int(first.LostCount, 3);
        Test.Bool(instance.PollEvent(out var second));
        Test.Int(second.LostCount, 5);
        Test.Bool(!instance.PollEvent(out _));
    }

    public static void AnInstanceThatCannotLoadItsFunctionsIsDestroyed()
    {
        using var simulated = new SimulatedRuntime(Headset);
        simulated.WithholdFunction("xrGetD3D12GraphicsRequirementsKHR");
        var refused = Catch<XrException>(() => XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12] }));
        Test.Bool(refused != null);
        Test.Contains(refused?.Message, "xrGetD3D12GraphicsRequirementsKHR");
        Test.Int(simulated.LiveInstanceCount, 0);
    }

    public static void AnInstanceDisposesOnceAndRefusesLaterUse()
    {
        using var simulated = new SimulatedRuntime(Headset);
        var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions());
        instance.Dispose();
        instance.Dispose();
        Test.Bool(Catch<ObjectDisposedException>(() => instance.PollEvent(out _)) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => instance.StringToPath(XrPaths.Head)) != null);
        Test.Bool(Catch<InvalidOperationException>(() => new SimulatedRuntime(Headset).Dispose()) != null);
    }

    private static void ExpectPathRefused(XrInstance instance, string path, string rule)
    {
        var refused = Catch<ArgumentException>(() => instance.StringToPath(path));
        Test.Bool(refused != null);
        Test.Contains(refused?.Message, rule);
    }

    private static T? Catch<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return null;
        }
        catch (T exception)
        {
            return exception;
        }
    }

    [UnmanagedCallersOnly]
    private static nint FakeGetInstanceProcAddr(nint vulkanInstance, byte* name)
    {
        var text = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name);
        if (text.SequenceEqual("vkCreateInstance"u8))
            return (nint)(delegate* unmanaged<nint, nint, nint*, int>)&FakeCreateInstance;
        if (text.SequenceEqual("vkCreateDevice"u8))
            return (nint)(delegate* unmanaged<nint, nint, nint, nint*, int>)&FakeCreateDevice;
        return 0;
    }

    [UnmanagedCallersOnly]
    private static int FakeCreateInstance(nint createInfo, nint allocator, nint* instance)
    {
        seenInstanceCreateInfo = createInfo;
        seenInstanceAllocator = allocator;
        *instance = FakeVulkanInstance;
        return 0;
    }

    [UnmanagedCallersOnly]
    private static int FakeCreateDevice(nint physicalDevice, nint createInfo, nint allocator, nint* device)
    {
        seenPhysicalDevice = physicalDevice;
        seenDeviceCreateInfo = createInfo;
        *device = FakeVulkanDevice;
        return 0;
    }
}
