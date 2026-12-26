using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Ignore file, options and error paths.</summary>
public sealed class IgnoreAndOptionsTests
{
    private static TempProject ProjectWithBrokenScene()
    {
        var project = new TempProject();
        project.Write("Assets/Main.unity", Fixtures.Scene(Fixtures.GuidMissing));
        return project;
    }

    [Fact]
    public void ReadsTheDefaultIgnoreFileOfTheProjectRoot()
    {
        using var project = ProjectWithBrokenScene();
        project.Write(".unity-asset-auditor-ignore", "# packages\n\n" + Fixtures.GuidMissing.ToUpperInvariant() + "  # com.example.package\n");
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void ReadsAnExplicitIgnoreFile()
    {
        using var project = ProjectWithBrokenScene();
        project.Write("ignore.txt", Fixtures.GuidMissing + "\n");
        Assert.Single(AssetAuditor.Audit(project.Root));
        var options = new AuditOptions { IgnoreFile = Path.Combine(project.Root, "ignore.txt") };
        Assert.Empty(AssetAuditor.Audit(project.Root, options));
    }

    [Fact]
    public void AcceptsIgnoredGuidsFromTheOptions()
    {
        using var project = ProjectWithBrokenScene();
        var options = new AuditOptions { IgnoredGuids = new List<string> { Fixtures.GuidMissing } };
        Assert.Empty(AssetAuditor.Audit(project.Root, options));
    }

    [Fact]
    public void RejectsAnIgnoreFileLineThatIsNotAGuid()
    {
        using var project = ProjectWithBrokenScene();
        project.Write(".unity-asset-auditor-ignore", "# ok\nnot-a-guid\n");
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root));
        Assert.Equal("INVALID_IGNORE_FILE", error.Code);
        Assert.Contains("line 2", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAMissingExplicitIgnoreFile()
    {
        using var project = ProjectWithBrokenScene();
        var options = new AuditOptions { IgnoreFile = Path.Combine(project.Root, "missing.txt") };
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root, options));
        Assert.Equal("IGNORE_FILE_NOT_FOUND", error.Code);
    }

    [Fact]
    public void RejectsAnIgnoreFileAboveTheSizeLimit()
    {
        using var project = ProjectWithBrokenScene();
        project.Write(".unity-asset-auditor-ignore", Fixtures.GuidMissing + "\n");
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root, new AuditOptions { MaxFileBytes = 5 }));
        Assert.Equal("IGNORE_FILE_TOO_LARGE", error.Code);
    }

    [Fact]
    public void RejectsInvalidOptions()
    {
        using var project = ProjectWithBrokenScene();
        var invalid = new List<AuditOptions>
        {
            new() { MaxTextureSize = 0 },
            new() { MaxFileBytes = 0 },
            new() { MaxFiles = 0 },
            new() { IgnoredGuids = new List<string> { "xyz" } },
            new() { IgnoredGuids = null! },
        };
        foreach (var options in invalid)
        {
            var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root, options));
            Assert.Equal("INVALID_OPTIONS", error.Code);
        }
    }

    [Fact]
    public void RejectsMoreFilesThanTheLimit()
    {
        using var project = new TempProject();
        project.Write("Assets/a.meta", Fixtures.PlainMeta(Fixtures.GuidA));
        project.Write("Assets/b.meta", Fixtures.PlainMeta(Fixtures.GuidB));
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root, new AuditOptions { MaxFiles = 1 }));
        Assert.Equal("TOO_MANY_FILES", error.Code);
        Assert.Empty(AssetAuditor.Audit(project.Root, new AuditOptions { MaxFiles = 2 }));
    }

    [Fact]
    public void RejectsAProjectWithoutAssets()
    {
        using var project = new TempProject();
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root));
        Assert.Equal("NO_ASSETS_FOLDER", error.Code);
        var blank = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(string.Empty));
        Assert.Equal("NO_ASSETS_FOLDER", blank.Code);
        Assert.Throws<ArgumentNullException>(() => AssetAuditor.Audit(null!));
    }

    [Fact]
    public void ReturnsNoFindingsForAnEmptyAssetsFolder()
    {
        using var project = new TempProject();
        Directory.CreateDirectory(Path.Combine(project.Root, "Assets"));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void TheReadmeExampleRuns()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1));
        var findings = AssetAuditor.Audit(project.Root, new AuditOptions { MaxTextureSize = 2048 });
        Assert.StartsWith("Assets/big.png.meta:7 TEXTURE_TOO_LARGE", AssetAuditor.ToText(findings), StringComparison.Ordinal);
    }
}
