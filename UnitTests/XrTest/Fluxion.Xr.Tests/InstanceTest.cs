// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fluxion.Xr.Simulation;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr.Tests;

/// <summary>Instances, systems, paths and events, against the simulated runtime.</summary>
internal static unsafe class InstanceTest
{
    private const ulong SimulatedAdapterLuid = 0x0000_0001_0000_2A2A;
    private const string NotOffered = "XR_EXT_not_real";
    private const string AddedLate = "XR_EXT_added_late";
    private const nint FakeDeviceHandle = 0x6000;
    private const nint VulkanCreateInfo = 0x1000;
    private const nint VulkanAllocator = 0x2000;
    private const nint FakeVulkanInstance = 0x3000;
    private const nint FakeVulkanPhysicalDevice = 0x4000;
    private const nint FakeVulkanDevice = 0x5000;
    private const int MaxFakeDevices = 4;
    private const nint FakeDeviceStep = 0x100;
    private const int IdPropertiesLuidOffset = 48;
    private const int IdPropertiesLuidValidOffset = 60;
    private const int IdPropertiesType = 1000071004;
    private const ulong OtherAdapterLuid = 0x0000_0001_0000_1111;

    // The parts of the Vulkan structures the loader test writes, by offset: VkApplicationInfo and VkInstanceCreateInfo.
    private const int VkApplicationInfoSize = 48;
    private const int VkApplicationInfoApiVersionOffset = 44;
    private const uint VulkanApiVersion11 = 1u << 22 | 1u << 12;
    private const int VkInstanceCreateInfoSize = 64;
    private const int VkInstanceCreateInfoApplicationInfoOffset = 24;
    private const int VkStructureTypeInstanceCreateInfo = 1;

    private static readonly SimulatedHeadset Headset = new("Test Headset", 1832, 1920, 2064, 2208,
        new Fovf { AngleLeft = -0.9f, AngleRight = 0.8f, AngleUp = 0.9f, AngleDown = -1.0f },
        new Fovf { AngleLeft = -0.8f, AngleRight = 0.9f, AngleUp = 0.9f, AngleDown = -1.0f },
        0.063f, [72f, 90f], XrPaths.OculusTouch);

    // What the fake Vulkan functions were called with.
    private static nint seenInstanceCreateInfo;
    private static nint seenInstanceAllocator;
    private static nint seenDeviceCreateInfo;
    private static nint seenPhysicalDevice;
    private static nint seenDeviceInstance;

    // The fake Vulkan loader's physical devices: how many, and the adapter LUID each reports.
    private static int fakeDeviceCount = 1;
    private static readonly ulong[] FakeDeviceLuids = new ulong[MaxFakeDevices];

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
        seenInstanceCreateInfo = seenInstanceAllocator = seenDeviceCreateInfo = seenPhysicalDevice = seenDeviceInstance = 0;
        fakeDeviceCount = 1;

        var vulkanResult = system!.CreateVulkanInstance((nint)(delegate* unmanaged<nint, byte*, nint>)&FakeGetInstanceProcAddr,
                                                        VulkanCreateInfo, VulkanAllocator, out var vulkanInstance);
        Test.Int(vulkanResult, 0);
        Test.Bool(vulkanInstance == FakeVulkanInstance);
        Test.Bool(seenInstanceCreateInfo == VulkanCreateInfo);
        Test.Bool(seenInstanceAllocator == VulkanAllocator);

        // The runtime lists the devices on the instance it was given, not a made-up one.
        var physicalDevice = system.VulkanPhysicalDevice(vulkanInstance);
        Test.Bool(physicalDevice == FakeVulkanPhysicalDevice);

        vulkanResult = system.CreateVulkanDevice((nint)(delegate* unmanaged<nint, byte*, nint>)&FakeGetInstanceProcAddr,
                                                 physicalDevice, VulkanCreateInfo, VulkanAllocator, out var vulkanDevice);
        Test.Int(vulkanResult, 0);
        Test.Bool(vulkanDevice == FakeVulkanDevice);
        Test.Bool(seenPhysicalDevice == physicalDevice);
        Test.Bool(seenDeviceCreateInfo == VulkanCreateInfo);

        // vkCreateDevice is looked up on the Vulkan instance, which a real loader answers for no other.
        Test.Bool(seenDeviceInstance == FakeVulkanInstance);

        // A Vulkan instance the runtime did not make is refused, whichever function asks.
        Test.Bool(Catch<XrException>(() => system.VulkanPhysicalDevice(FakeVulkanInstance + 8))?.Result == XrResult.ErrorValidationFailure);
    }

    // Among the physical devices of the Vulkan instance the runtime picks the one on the simulated adapter, else the first.
    public static void VulkanPicksTheDeviceOfTheAdapter()
    {
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.Vulkan2] });
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
        var loader = (nint)(delegate* unmanaged<nint, byte*, nint>)&FakeGetInstanceProcAddr;
        Test.Int(system!.CreateVulkanInstance(loader, VulkanCreateInfo, VulkanAllocator, out var vulkanInstance), 0);

        fakeDeviceCount = 3;
        FakeDeviceLuids[0] = OtherAdapterLuid;
        FakeDeviceLuids[1] = SimulatedAdapterLuid;
        FakeDeviceLuids[2] = OtherAdapterLuid;
        Test.Bool(system.VulkanPhysicalDevice(vulkanInstance) == FakeVulkanPhysicalDevice + FakeDeviceStep);

        FakeDeviceLuids[1] = OtherAdapterLuid;
        FakeDeviceLuids[2] = SimulatedAdapterLuid;
        Test.Bool(system.VulkanPhysicalDevice(vulkanInstance) == FakeVulkanPhysicalDevice + 2 * FakeDeviceStep);

        FakeDeviceLuids[2] = OtherAdapterLuid;
        Test.Bool(system.VulkanPhysicalDevice(vulkanInstance) == FakeVulkanPhysicalDevice);

        fakeDeviceCount = 0;
        Test.Bool(Catch<XrException>(() => system.VulkanPhysicalDevice(vulkanInstance))?.Result == XrResult.ErrorRuntimeFailure);
        fakeDeviceCount = 1;
    }

    // The same through the Vulkan loader installed on this machine, which answers as a loader does: the functions of an instance only through
    // that instance. Skipped where there is no loader, or no Vulkan device to list.
    public static void VulkanGoesThroughTheInstalledLoader()
    {
        // AMD's layer for laptops with two graphics cards hands out wrong devices in old drivers. This is its own switch to stay out.
        Environment.SetEnvironmentVariable("DISABLE_LAYER_AMD_SWITCHABLE_GRAPHICS_1", "1");
        if (!NativeLibrary.TryLoad("vulkan-1.dll", out var library))
            Test.Skip("no Vulkan loader on this machine");
        var loaderFunction = (delegate* unmanaged<nint, byte*, nint>)NativeLibrary.GetExport(library, "vkGetInstanceProcAddr");
        using var simulated = new SimulatedRuntime(Headset);
        using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.Vulkan2] });
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));

        // A VkInstanceCreateInfo that asks for Vulkan 1.1 and nothing else, written by offset.
        var application = stackalloc byte[VkApplicationInfoSize];
        new Span<byte>(application, VkApplicationInfoSize).Clear();
        *(uint*)(application + VkApplicationInfoApiVersionOffset) = VulkanApiVersion11;
        var createInfo = stackalloc byte[VkInstanceCreateInfoSize];
        new Span<byte>(createInfo, VkInstanceCreateInfoSize).Clear();
        *(int*)createInfo = VkStructureTypeInstanceCreateInfo;
        *(byte**)(createInfo + VkInstanceCreateInfoApplicationInfoOffset) = application;

        var vulkanResult = system!.CreateVulkanInstance((nint)loaderFunction, (nint)createInfo, 0, out var vulkanInstance);
        if (vulkanResult != 0)
            Test.Skip($"the loader made no Vulkan instance (VkResult {vulkanResult})");
        try
        {
            var refusal = Catch<XrException>(() => system.VulkanPhysicalDevice(vulkanInstance), out var found);
            if (refusal?.Result == XrResult.ErrorRuntimeFailure)
                Test.Skip("the loader lists no Vulkan device");
            Test.Bool(found != 0);

            // The device the runtime chose is one of the loader's own.
            var enumerate = (delegate* unmanaged<nint, uint*, nint*, int>)LoaderFunction(loaderFunction, vulkanInstance, "vkEnumeratePhysicalDevices\0"u8);
            var count = 0u;
            Test.Int(enumerate(vulkanInstance, &count, null), 0);
            var devices = new nint[count];
            fixed (nint* listed = devices)
                Test.Int(enumerate(vulkanInstance, &count, listed), 0);
            Test.Bool(devices.Contains(found));
        }
        finally
        {
            var destroy = (delegate* unmanaged<nint, nint, void>)LoaderFunction(loaderFunction, vulkanInstance, "vkDestroyInstance\0"u8);
            destroy(vulkanInstance, 0);
        }
    }

    private static nint LoaderFunction(delegate* unmanaged<nint, byte*, nint> loader, nint vulkanInstance, ReadOnlySpan<byte> terminatedName)
    {
        fixed (byte* name = terminatedName)
            return loader(vulkanInstance, name);
    }

    private static T? Catch<T>(Func<nint> action, out nint value) where T : Exception
    {
        value = 0;
        try
        {
            value = action();
            return null;
        }
        catch (T exception)
        {
            return exception;
        }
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

        // A part made only of dots is refused, however many dots, and a part that merely holds dots is a name.
        ExpectPathRefused(instance, "/user/.", "dots");
        ExpectPathRefused(instance, "/user/../hand", "dots");
        ExpectPathRefused(instance, "/user/.../hand", "dots");
        ExpectPathRefused(instance, "/....", "dots");
        Test.Bool(XrPaths.IsValid("/user/hand.left/a..b/.hidden", out _));
    }

    // The runtime's entry points are static: a program that outlives the simulator gets answers, not a crash.
    public static void AnEntryOfAGoneRuntimeAnswersAnError()
    {
        var simulated = new SimulatedRuntime(Headset);
        var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12] });
        Test.Bool(instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out _));
        var session = system!.CreateSession(GraphicsBinding.D3D12(FakeDeviceHandle, FakeDeviceHandle));
        var swapchain = session.CreateSwapchain(new SwapchainDesc { Format = 29, Width = 16, Height = 16 });
        var space = session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
        var set = instance.CreateActionSet("gameplay", "Gameplay");
        var action = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        var functions = instance.Functions;
        var getProcAddr = (delegate* unmanaged<ulong, byte*, nint*, XrResult>)simulated.Runtime.GetInstanceProcAddr;
        simulated.Dispose();

        var invalid = XrResult.ErrorHandleInvalid;
        Test.Bool(functions.DestroySession(session.Handle) == invalid);
        Test.Bool(functions.DestroySwapchain(swapchain.Handle) == invalid);
        Test.Bool(functions.DestroySpace(space.Handle) == invalid);
        Test.Bool(functions.DestroyActionSet(set.Handle) == invalid);
        Test.Bool(functions.DestroyAction(action.Handle) == invalid);
        var end = new Native.FrameEndInfo { Type = Native.StructureType.FrameEndInfo };
        Test.Bool(functions.EndFrame(session.Handle, &end) == invalid);
        nint function;
        fixed (byte* name = "xrCreateInstance\0"u8)
            Test.Bool(getProcAddr(0, name, &function) == invalid);
    }

    // The handles of one simulator are not the handles of the next: a stale one never names a live object.
    public static void AHandleOfAnEarlierRuntimeNamesNothingInTheNext()
    {
        ulong stale;
        using (var first = new SimulatedRuntime(Headset))
        {
            using var earlier = XrInstance.Create(first.Runtime, new InstanceOptions());
            stale = earlier.Handle;
        }
        using var second = new SimulatedRuntime(Headset);
        using var current = XrInstance.Create(second.Runtime, new InstanceOptions());
        Test.Bool(current.Handle != stale);
        Test.Bool(current.Functions.DestroyInstance(stale) == XrResult.ErrorHandleInvalid);
        Test.Int(second.LiveInstanceCount, 1);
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

    // Answers as a real loader does: only vkCreateInstance is known without an instance, the rest through the instance that was made.
    [UnmanagedCallersOnly]
    private static nint FakeGetInstanceProcAddr(nint vulkanInstance, byte* name)
    {
        var text = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name);
        if (text.SequenceEqual("vkCreateInstance"u8))
            return (nint)(delegate* unmanaged<nint, nint, nint*, int>)&FakeCreateInstance;
        if (vulkanInstance != FakeVulkanInstance)
        {
            seenDeviceInstance = vulkanInstance;
            return 0;
        }
        if (text.SequenceEqual("vkCreateDevice"u8))
        {
            seenDeviceInstance = vulkanInstance;
            return (nint)(delegate* unmanaged<nint, nint, nint, nint*, int>)&FakeCreateDevice;
        }
        if (text.SequenceEqual("vkEnumeratePhysicalDevices"u8))
            return (nint)(delegate* unmanaged<nint, uint*, nint*, int>)&FakeEnumeratePhysicalDevices;
        if (text.SequenceEqual("vkGetPhysicalDeviceProperties2"u8))
            return (nint)(delegate* unmanaged<nint, byte*, void>)&FakeGetPhysicalDeviceProperties2;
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

    private const int VulkanIncomplete = 5;

    [UnmanagedCallersOnly]
    private static int FakeEnumeratePhysicalDevices(nint vulkanInstance, uint* count, nint* devices)
    {
        var available = (uint)fakeDeviceCount;
        if (devices == null)
        {
            *count = available;
            return 0;
        }
        var written = Math.Min(*count, available);
        for (var index = 0; index < written; index++)
            devices[index] = FakeVulkanPhysicalDevice + index * FakeDeviceStep;
        *count = written;
        return written < available ? VulkanIncomplete : 0;
    }

    // Fills the identity properties found in the chain of the structure given with the device's LUID.
    [UnmanagedCallersOnly]
    private static void FakeGetPhysicalDeviceProperties2(nint physicalDevice, byte* properties)
    {
        var index = (int)((physicalDevice - FakeVulkanPhysicalDevice) / FakeDeviceStep);
        for (var link = *(byte**)(properties + sizeof(nint)); link != null; link = *(byte**)(link + sizeof(nint)))
        {
            if (*(int*)link != IdPropertiesType)
                continue;
            *(ulong*)(link + IdPropertiesLuidOffset) = FakeDeviceLuids[index];
            *(uint*)(link + IdPropertiesLuidValidOffset) = 1;
        }
    }
}
