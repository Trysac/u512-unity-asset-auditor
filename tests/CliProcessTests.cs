using System.Diagnostics;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Starts the built console project in cli/ as a separate process.</summary>
public sealed class CliProcessTests
{
    private const string BigMeta = "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  platformSettings:\n  - serializedVersion: 3\n    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 4096\n    textureCompression: 1\n    overridden: 0\n";

    private static async Task<(int Code, string Out, string Err)> StartCli(List<string> args)
    {
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add("run");
        info.ArgumentList.Add("--project");
        info.ArgumentList.Add(SchemaValidator.RepositoryPath("cli/Cli.csproj"));
        info.ArgumentList.Add("--");
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("the process did not start");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(300));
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
    public async Task TheBuiltCommandWritesAToolReportAndExitsWithOne()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", BigMeta);
        var result = await StartCli([project.Root, "--format", "json", "--max-texture-size", "2048"]);
        Assert.Contains("\"rule\":\"TEXTURE_TOO_LARGE\"", result.Out, StringComparison.Ordinal);
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.LoadSchema(), result.Out));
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

    [Fact]
    public async Task TheBuiltCommandExitsWithThreeWhenAssetsHasNoAsset()
    {
        using var project = new TempProject();
        Directory.CreateDirectory(Path.Combine(project.Root, "Assets"));
        var result = await StartCli([project.Root, "--format", "json"]);
        Assert.Equal(3, result.Code);
        Assert.Contains("\"verdict\":\"not_measured\"", result.Out, StringComparison.Ordinal);
    }
}
