# Fluxion XR

A C# binding to OpenXR for Windows. It finds the active OpenXR runtime itself and negotiates with it, so no Khronos loader is needed. Part of [Fluxion](https://github.com/kisstp2006/fluxion-engine), in C# for .NET 10: instances, systems, sessions, swapchains, spaces, the frame loop and actions, on Direct3D 11, Direct3D 12 and Vulkan. It needs no JIT: it is tested compiled ahead of time with NativeAOT, with no trimming or AOT warnings, and a steady frame allocates nothing.

```csharp
using Fluxion.Xr;

if (!XrRuntime.TryLoad(out var runtime, out var why))
{
    Console.Error.WriteLine(why);                     // names the file and what is wrong with it; nothing is thrown
    return;
}

using var instance = XrInstance.Create(runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12] });
if (!instance.TryGetSystem(FormFactor.HeadMountedDisplay, out var system, out var result))
{
    Console.Error.WriteLine($"no headset: {result}");
    return;
}

var requirements = system.D3D12Requirements();        // the adapter to make the device on
using var session = system.CreateSession(GraphicsBinding.D3D12(device, queue));
using var space = session.CreateReferenceSpace(ReferenceSpaceType.Local, Posef.Identity);
var view = system.Views[0];
using var left = session.CreateSwapchain(new SwapchainDesc { Usage = SwapchainUsageFlags.ColorAttachment, Format = format, Width = view.RecommendedWidth, Height = view.RecommendedHeight });
// the same for the right eye; each swapchain's Images are the runtime's own ID3D12Resource pointers

while (running)
{
    while (instance.PollEvent(out var xrEvent))        // never throws; Ready: session.Begin(); Stopping: session.End()
        Handle(xrEvent);
    if (instance.IsLost || session.IsLost)             // the runtime went away: stop, dispose everything, start again if you like
        break;

    session.WaitFrame(out var frame);
    session.BeginFrame();
    session.Layers.Clear();
    if (frame.ShouldRender)
    {
        session.LocateViews(frame.PredictedDisplayTime, space, views, out _);
        left.Acquire(out var index);
        left.Wait();
        Draw(left.Images[(int)index]);                  // your own graphics API, on the device the session was made with
        left.Release();
        session.Layers.AddProjection(space, projectionViews);
    }
    session.EndFrame(frame.PredictedDisplayTime, EnvironmentBlendMode.Opaque);
}
```

Mistakes in setup throw `XrException`, which carries the `XrResult` and the name of the call. The calls of a frame (wait, begin and end frame, locate views and spaces, acquire, wait and release images, sync, action states and haptics) return the `XrResult` instead, so a session the runtime loses never throws in the middle of a frame: `session.IsLost` turns true and everything can still be disposed, in any order. `PollEvent` is part of the loop and never throws for the runtime's answers either: it says false when it has no event or cannot get one. A lost instance (`ErrorInstanceLost`, which the runtime announces ahead with an `InstanceLossPending` event) turns `instance.IsLost` and the `IsLost` of every session true, from the poll or from any call of the frame. A frame goes round wait, begin and end also when `ShouldRender` is false, ending with no layers. Disposing the instance disposes what hangs from it, children first.

## Finding the runtime

`XrRuntime.TryLoad` reads the manifest named by the `XR_RUNTIME_JSON` environment variable, or else the `ActiveRuntime` value of `HKLM\SOFTWARE\Khronos\OpenXR\1` in the 64-bit registry view. It loads the library the manifest names, and negotiates through `xrNegotiateLoaderRuntimeInterface`, or through the function the manifest's `functions` object names. A missing value, a manifest that is not JSON, a library that does not load and a runtime that refuses all come back as `false` with a reason that names the file.

## The simulated runtime

`Fluxion.Xr.Simulation` is an OpenXR runtime written in C#: its `xrGetInstanceProcAddr` hands out `[UnmanagedCallersOnly]` functions, so a program under test goes through the same code path as with a real runtime, with no headset and no service. It has a headset to configure (`SimulatedHeadset`: eye sizes, fields of view, refresh rates, controllers, and a visibility mask per eye, by default the corners outside the ellipse inscribed in the eye's field of view), a head and hands to move, masks to change (`SetVisibilityMask`, which tells the sessions with an event), inputs to set, haptics to read back, and events to send (`Show`, `Focus`, `Hide`, `Stop`, `Lose`, `LoseInstance`). It is stricter than a real runtime in places, so that a program that passes its tests works in the headset: it answers `ErrorCallOrderInvalid` to a second `WaitFrame` before `BeginFrame` (a real runtime blocks), refuses a second session on an instance and an interaction profile the instance has no extension for, keeps an action set that was attached fixed for good, and refuses a layer whose swapchain released no image in the frame. For Vulkan it asks the application's own loader, through the Vulkan instance `xrCreateVulkanInstanceKHR` made, for the physical devices and picks the one on the simulated adapter. A swapchain's images come from an `ISimulatedImages`: the default are handles with nothing behind them, and a program that draws into them gives its own, made on its own graphics device, as `Tools/XrCheck` does.

```csharp
using var simulated = new SimulatedRuntime(SimulatedHeadset.Default);
using var instance = XrInstance.Create(simulated.Runtime, new InstanceOptions { Extensions = [XrExtensions.D3D12] });
```

## Extensions

| Extension | For |
|---|---|
| `XR_KHR_D3D11_enable` | sessions on Direct3D 11 |
| `XR_KHR_D3D12_enable` | sessions on Direct3D 12 |
| `XR_KHR_vulkan_enable2` | sessions on Vulkan, the runtime making the instance and picking the device |
| `XR_KHR_composition_layer_depth` | a depth image with each eye of a projection layer |
| `XR_FB_display_refresh_rate` | the display's refresh rates, and asking for one |
| `XR_KHR_visibility_mask` | each eye's hidden and visible area and the edge between them, so that the pixels the lens hides are never shaded |
| `XR_META_touch_controller_plus` | the Quest Touch Plus controllers' interaction profile |
| `XR_EXT_hand_tracking` | the joints of the player's bare hands |

With the mask, a session reads each eye's mask into a `VisibilityMask` the program keeps, once at the start and again at each `VisibilityMaskChanged` event: `session.GetVisibilityMask(eye, VisibilityMaskType.HiddenTriangleMesh, mask)`. Its arrays are reused, so reading again allocates nothing; the points lie on the plane one unit in front of the eye, from the tangents of its field of view's angles, and triangles wind counter-clockwise.

Beside these, the core: the instance and its events, systems and view configurations, sessions and their states, reference and action spaces, swapchains, projection and quad layers, the frame loop, action sets, actions of every type, bindings per interaction profile (`/interaction_profiles/oculus/touch_controller` and Touch Plus) and haptics.

## Tests and the check tool

```sh
zig build test                                          # on .NET 10, against the simulated runtime and the one installed
zig build test-aot                                      # the same, compiled ahead of time with NativeAOT
zig build test-layout -Dopenxr-include=<include folder> # every struct size, field offset and constant against Khronos's headers
zig build xrcheck -- --seconds 10                       # a colour into each eye of the headset on this machine
zig build xrcheck -- --simulated --seconds 3            # the same, into a simulated headset, on the default adapter (the simulator's own is made up)
```

The tests run on the simulated runtime and, where this machine has one, the installed runtime, which may have no headset connected. `test-layout` compiles a small C file of ours against the `include` folder of an OpenXR-SDK release, which is never copied here, and compares what the C compiler measures with the declarations. The tests also hold a steady frame, with and without actions and with a changed mask read again, to allocating nothing.

`xrcheck` makes an instance wanting Direct3D 12, depth, refresh rates and Touch Plus, opens a [Fluxion RHI](https://github.com/kisstp2006/fluxion-rhi) device on the adapter the runtime names, makes a swapchain per eye at the recommended size and clears each eye to its own colour (left red, right blue) for the seconds asked. It prints the runtime and its version, the system, the view sizes, both eyes' fields of view, the refresh rates, the swapchain formats, the interaction profile after attaching an action set, the frames ended and rendered, and the longest gap between `WaitFrame` returns. The exit code is 0 when every frame ended, 1 when something failed, and 2 when there is no headset to draw into (connect it over Link and run again). Only `xrcheck` needs Fluxion RHI: Zig fetches it, builds its shared library and hands it to dotnet, and the library and its tests do not touch it. `zig build` shows a failing exit code as its own error; the exit codes are the program's when it is run directly.

## License

MIT OR Apache-2.0, at your option, see [LICENSE-MIT](LICENSE-MIT) and [LICENSE-APACHE](LICENSE-APACHE). The declarations are written from the published OpenXR specification: no file of Khronos's SDK is in this repo.
