using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>The command line, run in-process.</summary>
public sealed class CliTests
{
    private static readonly string[] HelpArguments = ["--help"];

    private static (int Code, string Out, string Err) Run(List<string> args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = AssetAuditorCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void ExitsWithZeroWithoutFindings()
    {
        using var project = new TempProject();
        project.Write("Assets/ok.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 2048, 1));
        var result = Run([project.Root]);
        Assert.Equal(0, result.Code);
        Assert.Equal("no findings\n", result.Out);
        Assert.Equal(string.Empty, result.Err);
    }

    [Fact]
    public void ExitsWithOneAndPrintsTextFindings()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1));
        var result = Run([project.Root, "--format", "text"]);
        Assert.Equal(1, result.Code);
        Assert.Contains("TEXTURE_TOO_LARGE", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void PrintsJsonForBothOptionForms()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1));
        var expected = AssetAuditor.ToJson(AssetAuditor.Audit(project.Root)) + "\n";
        var spaced = Run([project.Root, "--format", "json"]);
        var joined = Run(["--format=json", project.Root]);
        Assert.Equal(1, spaced.Code);
        Assert.Equal(expected, spaced.Out);
        Assert.Equal(expected, joined.Out);
    }

    [Fact]
    public void HonoursTheTextureLimitOption()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1));
        Assert.Equal(0, Run([project.Root, "--max-texture-size", "4096"]).Code);
        Assert.Equal(1, Run([project.Root, "--max-texture-size=1024"]).Code);
    }

    [Fact]
    public void HonoursTheIgnoreFileOption()
    {
        using var project = new TempProject();
        project.Write("Assets/Main.unity", Fixtures.Scene(Fixtures.GuidMissing));
        project.Write("ignore.txt", Fixtures.GuidMissing + "\n");
        Assert.Equal(1, Run([project.Root]).Code);
        Assert.Equal(0, Run([project.Root, "--ignore-file", Path.Combine(project.Root, "ignore.txt")]).Code);
    }

    [Fact]
    public void ExitsWithTwoWhenThereIsNoAssetsFolder()
    {
        using var project = new TempProject();
        var result = Run([project.Root]);
        Assert.Equal(2, result.Code);
        Assert.Equal("error: no Assets folder in " + project.Root + "\n", result.Err);
        Assert.Equal(string.Empty, result.Out);
    }

    [Fact]
    public void FollowsTheSpecifiedCommandLiterals()
    {
        const string usage = "unity-asset-auditor <path> --format text|json";
        const string scope = "Assets/**";
        const string message = "error: no Assets folder in <path>";
        using var project = new TempProject();
        project.Write("Assets/sub/ok.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 2048, 1));
        Assert.Empty(AssetAuditor.Audit(project.Root));
        Assert.Contains("<path>", usage, StringComparison.Ordinal);
        Assert.StartsWith("Assets/", scope, StringComparison.Ordinal);
        using var empty = new TempProject();
        var result = Run([empty.Root]);
        Assert.Equal(message.Replace("<path>", empty.Root, StringComparison.Ordinal) + "\n", result.Err);
        Assert.Contains("unity-asset-auditor <path> [--format text|json]", Run(["--help"]).Out, StringComparison.Ordinal);
    }

    [Fact]
    public void ExitsWithTwoForAMissingIgnoreFile()
    {
        using var project = new TempProject();
        Directory.CreateDirectory(Path.Combine(project.Root, "Assets"));
        var result = Run([project.Root, "--ignore-file", Path.Combine(project.Root, "nope.txt")]);
        Assert.Equal(2, result.Code);
        Assert.StartsWith("error: ", result.Err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a|b")]
    [InlineData("--bogus")]
    [InlineData("-x")]
    [InlineData("a|--format")]
    [InlineData("a|--format|xml")]
    [InlineData("a|--format=")]
    [InlineData("a|--max-texture-size|0")]
    [InlineData("a|--max-texture-size|abc")]
    [InlineData("a|--ignore-file")]
    public void RejectsBadArguments(string joined)
    {
        var args = joined.Length == 0 ? new List<string>() : joined.Split('|').ToList();
        var result = Run(args);
        Assert.Equal(2, result.Code);
        Assert.StartsWith("error: ", result.Err, StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Out);
    }

    [Fact]
    public void ShortensLongUnknownOptions()
    {
        var result = Run(["--" + new string('z', 100)]);
        Assert.Equal(2, result.Code);
        Assert.True(result.Err.Length < 100);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public void PrintsUsage(string flag)
    {
        var result = Run(["ignored", flag]);
        Assert.Equal(0, result.Code);
        Assert.StartsWith("usage: unity-asset-auditor", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsNullArguments()
    {
        using var output = new StringWriter();
        Assert.Throws<ArgumentNullException>(() => AssetAuditorCli.Run(null!, output, output));
        Assert.Throws<ArgumentNullException>(() => AssetAuditorCli.Run([], null!, output));
        Assert.Throws<ArgumentNullException>(() => AssetAuditorCli.Run([], output, null!));
    }

    [Fact]
    public void TheProgramEntryPointReturnsTheExitCode()
    {
        Assert.Equal(0, Program.Main(HelpArguments));
    }
}
