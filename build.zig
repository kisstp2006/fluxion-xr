// SPDX-License-Identifier: MIT OR Apache-2.0

const std = @import("std");
const builtin = @import("builtin");

const tests = "UnitTests/XrTest/Fluxion.Xr.Tests/Fluxion.Xr.Tests.csproj";
const xrcheck = "Tools/XrCheck/Fluxion.Xr.Check/Fluxion.Xr.Check.csproj";

// The library is C#: Zig only drives dotnet, so that the build is the same
// command as in the other Fluxion libraries.
pub fn build(b: *std.Build) void {
    const target = b.standardTargetOptions(.{});
    const dotnet = b.option([]const u8, "dotnet", "Path to the .NET SDK's dotnet") orelse "dotnet";
    const openxr_include = b.option([]const u8, "openxr-include", "Folder that holds Khronos's openxr folder of headers; only test-layout reads them");

    // zig build test [-- Group/Name ...]: finding and negotiating with the
    // OpenXR runtime, and the declarations; every filter given after `--`
    // selects the tests whose "group/name" holds it. The layout test skips
    // itself here: test-layout gives it the file it reads.
    const test_step = b.step("test", "Run the tests (.NET 10)");

    const run = b.addSystemCommand(&.{ dotnet, "run", "--configuration", "Release", "--project" });
    run.addFileArg(b.path(tests));
    run.addArg("--");
    run.addPassthruArgs();
    // Zig does not see the C# sources, so dotnet decides what is out of date.
    run.has_side_effects = true;
    test_step.dependOn(&run.step);

    // zig build test-aot [-- Group/Name ...]: the same tests, compiled ahead of
    // time as the engine is, which also proves nothing in the library needs the
    // JIT, reflection or code the trimmer would remove.
    const aot_step = b.step("test-aot", "Run the tests compiled ahead of time (NativeAOT)");
    const published = publishAot(b, dotnet, tests);
    const run_aot = std.Build.Step.Run.create(b, "run the tests ahead of time");
    run_aot.addFileArg(published.path(b, exe("Fluxion.Xr.Tests")));
    run_aot.addPassthruArgs();
    run_aot.has_side_effects = true;
    aot_step.dependOn(&run_aot.step);

    // zig build xrcheck [-- --seconds N --simulated]: draws a colour into each
    // eye of the connected headset through Fluxion RHI, and prints what the
    // runtime offered and how the frames went. Only this tool needs Fluxion
    // RHI, so the library and its tests build without it.
    const xrcheck_step = b.step("xrcheck", "Draw a colour into each eye of a headset, real or --simulated");
    if (b.lazyDependency("fluxion_rhi", .{ .target = target })) |rhi| {
        const run_check = dotnetRun(b, dotnet, xrcheck, rhi);
        run_check.addArg("--");
        run_check.addPassthruArgs();
        xrcheck_step.dependOn(&run_check.step);
    }

    // zig build test-layout -Dopenxr-include=<dir>: layout.c is compiled against
    // Khronos's headers, which are never copied into this repo, and prints what
    // the C compiler measures; the layout test compares that with the C#
    // declarations.
    const layout_step = b.step("test-layout", "Compare the declarations with Khronos's headers (needs -Dopenxr-include)");
    const include_dir = openxr_include orelse {
        layout_step.dependOn(&b.addFail("test-layout needs -Dopenxr-include=<folder that holds the openxr folder of Khronos's headers>").step);
        return;
    };
    const layout_module = b.createModule(.{ .target = target, .optimize = .ReleaseSafe, .link_libc = true });
    layout_module.addCSourceFile(.{ .file = b.path("UnitTests/XrTest/Layout/layout.c") });
    layout_module.addIncludePath(.{ .cwd_relative = include_dir });
    const layout_printer = b.addExecutable(.{ .name = "xr-layout", .root_module = layout_module });
    const print_layout = b.addRunArtifact(layout_printer);
    const layout_file = print_layout.captureStdOut(.{});

    const run_layout = b.addSystemCommand(&.{ dotnet, "run", "--configuration", "Release", "--project" });
    run_layout.addFileArg(b.path(tests));
    run_layout.addArgs(&.{ "--", "Layout", "--layout" });
    run_layout.addFileArg(layout_file);
    run_layout.has_side_effects = true;
    layout_step.dependOn(&run_layout.step);
}

fn exe(comptime name: []const u8) []const u8 {
    return if (builtin.os.tag == .windows) name ++ ".exe" else name;
}

fn dotnetRun(b: *std.Build, dotnet: []const u8, project: []const u8, rhi: *std.Build.Dependency) *std.Build.Step.Run {
    const run = b.addSystemCommand(&.{ dotnet, "run", "--configuration", "Release", "--project" });
    run.addFileArg(b.path(project));
    // Where the project finds Fluxion RHI and its shared library: in the
    // package Zig fetched and built, not beside this checkout.
    run.addDirectoryArg2(rhi.path(""), .{ .prefix = "--property:FluxionRhiRoot=", .make_absolute = true });
    run.addDirectoryArg2(nativeOf(rhi, "fluxion_rhi").getEmittedBin().dirname(), .{ .prefix = "--property:FluxionRhiNativeDir=", .make_absolute = true });
    // Zig does not see the C# sources, so dotnet decides what is out of date.
    run.has_side_effects = true;
    return run;
}

fn publishAot(b: *std.Build, dotnet: []const u8, project: []const u8) std.Build.LazyPath {
    const publish = b.addSystemCommand(&.{ dotnet, "publish", "--configuration", "Release", "--use-current-runtime", "--property:PublishAot=true" });
    publish.addFileArg(b.path(project));
    publish.has_side_effects = true;
    return publish.addOutputDirectoryArg2("aot", .{ .prefix = "--output=", .make_absolute = true });
}

/// A library a dependency builds for its `native` step.
fn nativeOf(dep: *std.Build.Dependency, name: []const u8) *std.Build.Step.Compile {
    const native = dep.builder.top_level_steps.get("native") orelse @panic("no native step");
    for (native.step.dependencies.items) |step| {
        const install = step.cast(std.Build.Step.InstallArtifact) orelse continue;
        if (std.mem.eql(u8, install.artifact.name, name)) return install.artifact;
    }
    std.debug.panic("no {s} in the native step", .{name});
}
