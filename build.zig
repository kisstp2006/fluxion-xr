// SPDX-License-Identifier: BSD-3-Clause

const std = @import("std");

const tests = "UnitTests/XrTest/Fluxion.Xr.Tests/Fluxion.Xr.Tests.csproj";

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
