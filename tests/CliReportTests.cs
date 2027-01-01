using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>The command line with the C5 report, run in process with an injected clock.</summary>
public sealed class CliReportTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string BigMeta = "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  platformSettings:\n  - serializedVersion: 3\n    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 4096\n    textureCompression: 1\n    overridden: 0\n";

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = AssetAuditorCli.Run(args, output, error, () => Now);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void JsonFormatWritesAToolReportWithTheSummaryOnTheErrorStream()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", BigMeta);
        var result = Run(project.Root, "--format", "json", "--max-texture-size", "2048");
        Assert.Equal(1, result.Code);
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.LoadSchema(), result.Out));
        Assert.Contains("\"date\":\"2025-01-02T03:04:05Z\"", result.Out, StringComparison.Ordinal);
        Assert.Contains("\"rule\":\"TEXTURE_TOO_LARGE\"", result.Out, StringComparison.Ordinal);
        Assert.Equal("fail: 1 finding (1 error) in 1 file\n", result.Err);
    }

    [Fact]
    public void TextFormatListsTheFindingsWithThePlatform()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", BigMeta);
        var result = Run(project.Root, "--max-texture-size", "2048");
        Assert.Equal(1, result.Code);
        Assert.Contains("platform DefaultTexturePlatform", result.Out, StringComparison.Ordinal);
        Assert.EndsWith("1 finding\n", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void ACleanProjectPassesWithExitCodeZero()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\n");
        var result = Run(project.Root, "--format", "json");
        Assert.Equal(0, result.Code);
        Assert.Contains("\"verdict\":\"pass\"", result.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyAssetsFolderIsNotMeasuredWithExitCodeThree()
    {
        using var project = new TempProject();
        Directory.CreateDirectory(Path.Combine(project.Root, "Assets"));
        var text = Run(project.Root);
        Assert.Equal(3, text.Code);
        Assert.Equal("not_measured: the Assets folder has no asset\n", text.Out);
        var json = Run(project.Root, "--format", "json");
        Assert.Equal(3, json.Code);
        Assert.Contains("\"verdict\":\"not_measured\"", json.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void ALimitsFileSetsTheTextureLimitAndIsHashed()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", BigMeta);
        project.Write("high.json", "{\"max_texture_size\":8192}");
        project.Write("low.json", "{\"max_texture_size\":1024}");
        var high = Path.Combine(project.Root, "high.json");
        var passing = Run(project.Root, "--limits", high, "--format", "json");
        Assert.Equal(0, passing.Code);
        Assert.Contains(ToolReport.Sha256Hex(File.ReadAllBytes(high)), passing.Out, StringComparison.Ordinal);
        Assert.Equal(1, Run(project.Root, "--limits", Path.Combine(project.Root, "low.json")).Code);
        Assert.Equal(1, Run(project.Root, "--limits=" + high, "--max-texture-size", "1024").Code);
    }

    [Fact]
    public void ALimitMissingFromTheLimitsFileIsNoLimitAndFails()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", BigMeta);
        project.Write("empty.json", "{}");
        var path = Path.Combine(project.Root, "empty.json");
        var result = Run(project.Root, "--limits", path, "--format", "json");
        Assert.Equal(1, result.Code);
        Assert.Contains("\"rule\":\"no-limit\"", result.Out, StringComparison.Ordinal);
        Assert.DoesNotContain("TEXTURE_TOO_LARGE", result.Out, StringComparison.Ordinal);
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.LoadSchema(), result.Out));
        Assert.Equal(0, Run(project.Root, "--limits", path, "--max-texture-size", "8192").Code);
    }

    [Fact]
    public void ConfigurationAndUsageErrorsExitWithTwo()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\n");
        project.Write("bad.json", "{");
        var bad = Run(project.Root, "--limits", Path.Combine(project.Root, "bad.json"));
        Assert.Equal(2, bad.Code);
        Assert.StartsWith("error: ", bad.Err, StringComparison.Ordinal);
        Assert.Equal(2, Run(project.Root, "--limits").Code);
        Assert.Equal(2, Run(project.Root, "--bogus").Code);
        Assert.Equal(2, Run(project.Root, "--format", "xml").Code);
        Assert.Equal(2, Run(project.Root, "--max-texture-size", "0").Code);
        Assert.Equal(2, Run().Code);
        Assert.Equal(2, Run(project.Root, "other").Code);
    }

    [Fact]
    public void HelpNamesTheLimitsOptionAndANullClockIsRejected()
    {
        var help = Run("--help");
        Assert.Equal(0, help.Code);
        Assert.Contains("--limits", help.Out, StringComparison.Ordinal);
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.Throws<ArgumentNullException>(() => AssetAuditorCli.Run([], output, error, null!));
    }

    [Theory]
    [InlineData("--format", "--limits")]
    [InlineData("--limits", "--format")]
    [InlineData("--ignore-file", "--format")]
    public void AnOptionIsNeverTakenAsTheValueOfAnotherOption(string first, string second)
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", "m_Name: a\n");
        var result = Run(project.Root, first, second, "json");
        Assert.Equal(2, result.Code);
        Assert.Contains(first + " needs a value", result.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInvalidPathEndsWithExitCodeTwo()
    {
        var result = Run("bad\0path");
        Assert.Equal(2, result.Code);
        Assert.StartsWith("error: ", result.Err, StringComparison.Ordinal);
    }
}
