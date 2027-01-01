using System.Text;
using System.Text.Json;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>The tool-report.v1 (C5) report, the limits file and the exit codes. The fixtures are handwritten.</summary>
public sealed class ToolReportTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private const string BigMeta = "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  platformSettings:\n  - serializedVersion: 3\n    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 4096\n    textureCompression: 1\n    overridden: 0\n";

    private static readonly string Config = ToolReport.Sha256Hex(Encoding.UTF8.GetBytes("config"));

    private static Finding Sample(string code, string path, string message)
    {
        return new Finding(code, path, null, message);
    }

    [Fact]
    public void TheHashOfAbcIsTheKnownSha256()
    {
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", ToolReport.Sha256Hex(Encoding.ASCII.GetBytes("abc")));
    }

    [Fact]
    public void AReportOfAMixedProjectMatchesTheC5Schema()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", BigMeta);
        project.Write("Assets/dup1.png.meta", "fileFormatVersion: 2\nguid: 22222222222222222222222222222222\n");
        project.Write("Assets/dup2.png.meta", "fileFormatVersion: 2\nguid: 22222222222222222222222222222222\n");
        project.Write("Assets/broken.mat", "m: {fileID: 1, guid: 33333333333333333333333333333333, type: 3}\n");
        project.Write("Assets/blob.asset", "\0\0\0");
        var result = AssetAuditor.AuditProject(project.Root, new AuditOptions { MaxTextureSize = 2048 });
        var json = ToolReport.Build(result, Config, Now);

        Assert.Empty(SchemaValidator.Validate(SchemaValidator.LoadSchema(), json));
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("unity-asset-auditor", root.GetProperty("tool").GetString());
        Assert.Equal("2025-01-02T03:04:05Z", root.GetProperty("date").GetString());
        Assert.Equal("fail", root.GetProperty("verdict").GetString());
        Assert.Equal(5, root.GetProperty("inputs").GetArrayLength());
        var rules = root.GetProperty("findings").EnumerateArray().Select(f => f.GetProperty("rule").GetString()).ToList();
        Assert.Contains("TEXTURE_TOO_LARGE", rules);
        Assert.Contains("DUPLICATE_GUID", rules);
        Assert.Contains("BROKEN_REFERENCE", rules);
        Assert.Contains("SKIPPED_BINARY", rules);
        var large = root.GetProperty("findings").EnumerateArray().Single(f => f.GetProperty("rule").GetString() == "TEXTURE_TOO_LARGE");
        Assert.Equal(4096, large.GetProperty("value").GetInt64());
        Assert.Equal(2048, large.GetProperty("limit").GetInt64());
        var binary = root.GetProperty("findings").EnumerateArray().Single(f => f.GetProperty("rule").GetString() == "SKIPPED_BINARY");
        Assert.Equal(JsonValueKind.Null, binary.GetProperty("value").ValueKind);
        Assert.Equal("info", binary.GetProperty("severity").GetString());
    }

    [Fact]
    public void InputHashesMatchTheFileBytes()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", "abc");
        var result = AssetAuditor.AuditProject(project.Root);
        var input = Assert.Single(result.Inputs);
        Assert.Equal("Assets/a.mat", input.Path);
        Assert.Equal(ToolReport.Sha256Hex(File.ReadAllBytes(Path.Combine(project.Root, "Assets", "a.mat"))), input.Sha256);
    }

    [Fact]
    public void VerdictsAndExitCodesFollowTheContract()
    {
        using var clean = new TempProject();
        clean.Write("Assets/a.png.meta", "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\n");
        var pass = AssetAuditor.AuditProject(clean.Root);
        Assert.Equal("pass", ToolReport.Verdict(pass));
        Assert.Equal(0, ToolReport.ExitCode(pass));

        using var broken = new TempProject();
        broken.Write("Assets/a.mat", "m: {guid: 33333333333333333333333333333333}\n");
        var fail = AssetAuditor.AuditProject(broken.Root);
        Assert.Equal("fail", ToolReport.Verdict(fail));
        Assert.Equal(1, ToolReport.ExitCode(fail));

        using var binary = new TempProject();
        binary.Write("Assets/a.asset", "\0\0");
        var advisory = AssetAuditor.AuditProject(binary.Root);
        Assert.Equal("advisory", ToolReport.Verdict(advisory));
        Assert.Equal(0, ToolReport.ExitCode(advisory));

        using var empty = new TempProject();
        Directory.CreateDirectory(Path.Combine(empty.Root, "Assets"));
        var none = AssetAuditor.AuditProject(empty.Root);
        Assert.Equal("not_measured", ToolReport.Verdict(none));
        Assert.Equal(3, ToolReport.ExitCode(none));
        Assert.Equal("not_measured: the Assets folder has no asset", ToolReport.Summary(none));
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.LoadSchema(), ToolReport.Build(none, Config, Now)));
    }

    [Fact]
    public void ASkippedTooLargeFileIsAWarningAndNeverAPass()
    {
        var finding = Sample(FindingCodes.SkippedTooLarge, "Assets/a.mat", "too large");
        var result = new AuditResult([finding], [new Measure(null, 5L)], [], 1);
        Assert.Equal("warning", ToolReport.Severity(FindingCodes.SkippedTooLarge));
        Assert.Equal("advisory", ToolReport.Verdict(result));
    }

    [Fact]
    public void AnUnknownRuleIsAnError()
    {
        var result = new AuditResult([Sample("OTHER_RULE", "Assets/a", "x")], [new Measure("v", 1)], [], 1);
        Assert.Equal("error", ToolReport.Severity("OTHER_RULE"));
        Assert.Equal(1, ToolReport.ExitCode(result));
        Assert.Equal("fail: 1 finding (1 error) in 1 file", ToolReport.Summary(result));
    }

    [Fact]
    public void LongTextIsClippedToTheSchemaLimits()
    {
        var message = new string('m', 299) + "\U0001F600" + new string('m', 50);
        var path = new string('p', 400);
        var result = new AuditResult([Sample("OTHER_RULE", path, message)], [new Measure(null, null)], [new InputFile(path, Config)], 1);
        var json = ToolReport.Build(result, Config, Now);
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.LoadSchema(), json));
    }

    [Fact]
    public void TheValidatorRejectsAReportWithAnExtraKey()
    {
        var errors = SchemaValidator.Validate(SchemaValidator.LoadSchema(), "{\"tool\":\"x\",\"extra\":1}");
        Assert.NotEmpty(errors);
    }

    [Fact]
    public void InvalidInputsThrowTypedErrors()
    {
        var result = new AuditResult([], [], [], 1);
        Assert.Throws<AssetAuditorException>(() => ToolReport.Build(result, "ABC", Now));
        Assert.Throws<ArgumentNullException>(() => ToolReport.Build(null!, Config, Now));
        Assert.Throws<AssetAuditorException>(() => new AuditResult([], [new Measure(null, null)], [], 0));
        Assert.Throws<AssetAuditorException>(() => new AuditResult([], [], [], -1));
        var odd = new AuditResult([Sample("OTHER_RULE", "Assets/a", "x")], [new Measure(1.5, null)], [], 1);
        Assert.Throws<AssetAuditorException>(() => ToolReport.Build(odd, Config, Now));
    }

    [Fact]
    public void WithFindingPutsTheNewFindingFirstAndKeepsTheOriginal()
    {
        var original = new AuditResult([Sample("A_RULE", "Assets/a", "x")], [new Measure(1, 2)], [], 1);
        var extended = original.WithFinding(Sample("no-limit", "limits.json", "y"), new Measure(null, null));
        Assert.Equal(2, extended.Findings.Count);
        Assert.Equal("no-limit", extended.Findings[0].Code);
        Assert.Single(original.Findings);
    }

    [Fact]
    public void TheToolVersionIsNotEmpty()
    {
        Assert.False(string.IsNullOrEmpty(ToolReport.ToolVersion));
    }

    [Fact]
    public void TheLimitsFileIsReadAndHashed()
    {
        using var project = new TempProject();
        project.Write("limits.json", "{\"max_texture_size\": 1024}");
        var path = Path.Combine(project.Root, "limits.json");
        var limits = LimitsFile.Load(path, 10000);
        Assert.Equal(1024, limits.MaxTextureSize);
        Assert.Equal(ToolReport.Sha256Hex(File.ReadAllBytes(path)), limits.Sha256);

        project.Write("empty.json", "{}");
        Assert.Null(LimitsFile.Load(Path.Combine(project.Root, "empty.json"), 10000).MaxTextureSize);
    }

    [Fact]
    public void InvalidLimitsFilesFailWithTypedErrors()
    {
        using var project = new TempProject();
        project.Write("list.json", "[]");
        project.Write("text.json", "{\"max_texture_size\": \"big\"}");
        project.Write("negative.json", "{\"max_texture_size\": -5}");
        project.Write("broken.json", "{");
        foreach (var name in new[] { "list.json", "text.json", "negative.json", "broken.json" })
        {
            var error = Assert.Throws<AssetAuditorException>(() => LimitsFile.Load(Path.Combine(project.Root, name), 10000));
            Assert.Equal("INVALID_LIMITS_FILE", error.Code);
        }
        var missing = Assert.Throws<AssetAuditorException>(() => LimitsFile.Load(Path.Combine(project.Root, "none.json"), 10000));
        Assert.Equal("LIMITS_FILE_NOT_FOUND", missing.Code);
        var large = Assert.Throws<AssetAuditorException>(() => LimitsFile.Load(Path.Combine(project.Root, "broken.json"), 0));
        Assert.Equal("LIMITS_FILE_TOO_LARGE", large.Code);
        Assert.Throws<ArgumentNullException>(() => LimitsFile.Load(null!, 10));
    }
}
