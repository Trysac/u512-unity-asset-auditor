using System.Diagnostics;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>
/// Starts the command as a separate process. The repository has a single library project, so the
/// test assembly is launched with a .NET startup hook (see StartupHook) that runs Program.Main.
/// </summary>
public sealed class CliProcessTests
{
    private static async Task<(int Code, string Out, string Err)> StartCli(List<string> args)
    {
        var assemblyPath = typeof(CliProcessTests).Assembly.Location;
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add(assemblyPath);
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }
        info.Environment["DOTNET_STARTUP_HOOKS"] = assemblyPath;
        info.Environment[StartupHook.EnabledVariable] = "1";

        using var process = Process.Start(info) ?? throw new InvalidOperationException("the process did not start");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return (process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            throw;
        }
    }

    [Fact]
    public async Task TheBuiltCommandReportsAnOversizedTextureWithExitCodeOne()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1));
        var result = await StartCli([project.Root, "--format", "json"]);
        Assert.Contains("TEXTURE_TOO_LARGE", result.Out, StringComparison.Ordinal);
        Assert.Equal(1, result.Code);
    }

    [Fact]
    public async Task TheBuiltCommandReportsAMissingAssetsFolderWithExitCodeTwo()
    {
        using var project = new TempProject();
        var result = await StartCli([project.Root]);
        Assert.Equal(2, result.Code);
        Assert.Equal("error: no Assets folder in " + project.Root + "\n", result.Err);
    }
}
