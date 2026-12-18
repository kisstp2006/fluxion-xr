// SPDX-License-Identifier: BSD-3-Clause

const std = @import("std");

const tests = "UnitTests/XrTest/Fluxion.Xr.Tests/Fluxion.Xr.Tests.csproj";

// The library is C#: Zig only drives dotnet, so that the build is the same
// command as in the other Fluxion libraries.
pub fn build(b: *std.Build) void {
    const dotnet = b.option([]const u8, "dotnet", "Path to the .NET SDK's dotnet") orelse "dotnet";

    // zig build test [-- Group/Name ...]: finding and negotiating with the
    // OpenXR runtime; every filter given after `--` selects the tests whose
    // "group/name" holds it.
    const test_step = b.step("test", "Run the tests (.NET 10)");

    const run = b.addSystemCommand(&.{ dotnet, "run", "--configuration", "Release", "--project" });
    run.addFileArg(b.path(tests));
    run.addArg("--");
    run.addPassthruArgs();
    // Zig does not see the C# sources, so dotnet decides what is out of date.
    run.has_side_effects = true;
    test_step.dependOn(&run.step);
}
