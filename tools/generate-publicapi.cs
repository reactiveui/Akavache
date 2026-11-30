// Copyright (c) 2019-2026 ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Regenerates the PublicAPI baseline files consumed by PublicApiSharp.Analyzers (PAS0001-PAS0005)
// for every shipped Akavache library, across each target framework that builds on this machine.
//
// Usage:
//   dotnet run --file tools/generate-publicapi.cs [project-path-filter]
//
// JOBS=<n> caps parallelism (default: processor count, at most 8).
using System.Diagnostics;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};
var ct = cts.Token;

var scriptDir = AppContext.GetData("EntryPointFileDirectoryPath") as string ?? Directory.GetCurrentDirectory();
var srcDir = Path.GetFullPath(Path.Combine(scriptDir, "..", "src"));
var filter = args.Length > 0 ? args[0] : string.Empty;
var jobs = int.TryParse(Environment.GetEnvironmentVariable("JOBS"), out var j) ? j : Math.Min(Environment.ProcessorCount, 8);
jobs = Math.Clamp(jobs, 1, 8);

var environment = new Dictionary<string, string>
{
    ["EnableWindowsTargeting"] = "true",
    ["CheckEolTargetFramework"] = "false",
    ["MinVerVersionOverride"] = Environment.GetEnvironmentVariable("MinVerVersionOverride") ?? "255.255.255-dev",
};

Console.WriteLine($"PublicAPI baseline generation: src={srcDir} filter={(filter.Length == 0 ? "<none>" : filter)} jobs={jobs}");

string[] excluded = ["tests", "benchmarks", "samples", "compat"];
var projects = Directory.EnumerateFiles(srcDir, "*.csproj", SearchOption.AllDirectories)
    .Where(p => !p.EndsWith("_wpftmp.csproj", StringComparison.Ordinal))
    .Where(p => !Path.GetRelativePath(srcDir, p).Split(Path.DirectorySeparatorChar).Any(s => excluded.Contains(s, StringComparer.Ordinal)))
    .Where(p => filter.Length == 0 || p.Contains(filter, StringComparison.Ordinal))
    .Order(StringComparer.Ordinal)
    .ToList();

var items = new List<(string Project, string Tfm)>();
foreach (var project in projects)
{
    var track = (await RunAsync("dotnet", ["msbuild", project, "-getProperty:TrackPublicApi", "-nologo"], srcDir, environment, ct)).Output.Trim();
    if (!string.Equals(track, "true", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine($"skip (TrackPublicApi != true): {project}");
        continue;
    }

    var tfms = (await RunAsync("dotnet", ["msbuild", project, "-getProperty:TargetFrameworks", "-nologo"], srcDir, environment, ct)).Output.Trim();
    if (tfms.Length == 0)
    {
        tfms = (await RunAsync("dotnet", ["msbuild", project, "-getProperty:TargetFramework", "-nologo"], srcDir, environment, ct)).Output.Trim();
    }

    foreach (var tfm in tfms.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        items.Add((project, tfm));
    }

    await RunAsync("dotnet", ["restore", project, "-v", "quiet"], srcDir, environment, ct);
}

var ok = 0;
var failed = 0;
await Parallel.ForEachAsync(items, new ParallelOptions { MaxDegreeOfParallelism = jobs, CancellationToken = ct }, async (item, token) =>
{
    var apiDir = Path.Combine(Path.GetDirectoryName(item.Project)!, "PublicAPI", item.Tfm);
    var baseline = Path.Combine(apiDir, "PublicAPI.txt");
    Directory.CreateDirectory(apiDir);
    var backup = File.Exists(baseline) ? await File.ReadAllTextAsync(baseline, token) : null;

    // An empty baseline makes the analyzer report the whole surface as PAS0001, which the fix writes back.
    // The file must exist: with no baseline the analyzer reports PAS0004, which has no fix.
    await File.WriteAllTextAsync(baseline, string.Empty, token);
    var result = await RunAsync(
        "dotnet",
        ["format", "analyzers", item.Project, "-f", item.Tfm, "--diagnostics", "PAS0001", "PAS0003", "--severity", "info", "-v", "quiet"],
        srcDir,
        environment,
        token);

    if (result.ExitCode == 0)
    {
        Interlocked.Increment(ref ok);
        Console.WriteLine($"OK   [{item.Tfm}] {item.Project}");
        return;
    }

    // Restore the previous baseline so a framework this machine cannot build is not wiped.
    if (backup is null)
    {
        File.Delete(baseline);
    }
    else
    {
        await File.WriteAllTextAsync(baseline, backup, token);
    }

    Interlocked.Increment(ref failed);
    Console.WriteLine($"FAIL [{item.Tfm}] {item.Project} (missing workload or SDK for this platform?)");
});

Console.WriteLine($"Done. generated: {ok}, failed: {failed}");
return failed == 0 ? 0 : 1;

static async Task<(int ExitCode, string Output)> RunAsync(string file, string[] arguments, string workingDirectory, Dictionary<string, string> environment, CancellationToken token)
{
    var info = new ProcessStartInfo(file)
    {
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    foreach (var argument in arguments)
    {
        info.ArgumentList.Add(argument);
    }

    foreach (var (key, value) in environment)
    {
        info.Environment[key] = value;
    }

    using var process = Process.Start(info)!;
    var output = process.StandardOutput.ReadToEndAsync(token);
    var error = process.StandardError.ReadToEndAsync(token);
    await process.WaitForExitAsync(token);
    await error;
    return (process.ExitCode, await output);
}
