using System.Globalization;
using FsCheck;
using FsCheck.Xunit;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Per-platform texture settings. The fixtures are handwritten, not exported from Unity.</summary>
public sealed class PlatformSettingsTests
{
    private const string ThreeBlocks = "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  platformSettings:\n  - serializedVersion: 3\n    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 2048\n    textureCompression: 1\n    overridden: 0\n  - serializedVersion: 3\n    buildTarget: Standalone\n    maxTextureSize: 8192\n    textureCompression: 0\n    overridden: 1\n  - serializedVersion: 3\n    buildTarget: Android\n    maxTextureSize: 16384\n    textureCompression: 0\n    overridden: 0\n  spriteSheet:\n    serializedVersion: 2\n";

    private static readonly AuditOptions Limit2048 = new() { MaxTextureSize = 2048 };

    private static string Meta(string platform, long size, int compression, bool overridden)
    {
        return "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  platformSettings:\n  - serializedVersion: 3\n    buildTarget: " + platform
            + "\n    maxTextureSize: " + size.ToString(CultureInfo.InvariantCulture)
            + "\n    textureCompression: " + compression.ToString(CultureInfo.InvariantCulture)
            + "\n    overridden: " + (overridden ? "1" : "0") + "\n";
    }

    [Fact]
    public void EachFindingNamesItsPlatformAndLine()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", ThreeBlocks);
        var findings = AssetAuditor.Audit(project.Root, Limit2048);
        Assert.Equal(2, findings.Count);
        var large = findings.Single(f => f.Code == FindingCodes.TextureTooLarge);
        var plain = findings.Single(f => f.Code == FindingCodes.TextureUncompressed);
        Assert.Equal(12, large.Line);
        Assert.Equal(13, plain.Line);
        Assert.Contains("platform Standalone", large.Message, StringComparison.Ordinal);
        Assert.Contains("platform Standalone", plain.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(findings, f => f.Message.Contains("Android", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "no-override-no-finding")]
    public void NoOverrideNoFinding()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", Meta("Android", 16384, 0, false));
        project.Write("Assets/b.png.meta", Meta("DefaultTexturePlatform", 2048, 1, false).Replace("1111", "2222", StringComparison.Ordinal));
        Assert.Empty(AssetAuditor.Audit(project.Root, Limit2048));
    }

    [Fact]
    public void TheDefaultPlatformBlockAppliesWithoutAnOverride()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", Meta("DefaultTexturePlatform", 4096, 0, false));
        var findings = AssetAuditor.Audit(project.Root, Limit2048);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, f => Assert.Contains("platform DefaultTexturePlatform", f.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void FlowStyleSettingsAreNotGuessed()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  platformSettings: [{buildTarget: Standalone, maxTextureSize: 8192, textureCompression: 0, overridden: 1}]\n");
        Assert.Empty(AssetAuditor.Audit(project.Root, Limit2048));
    }

    [Fact]
    public void AMetaWithoutBuildTargetKeepsTheFlatBehaviour()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n  maxTextureSize: 4096\n  textureCompression: 0\n");
        var findings = AssetAuditor.Audit(project.Root, Limit2048);
        Assert.Equal(2, findings.Count);
        Assert.DoesNotContain(findings, f => f.Message.Contains("platform", StringComparison.Ordinal));
    }

    [Fact]
    public void BlocksWithoutATargetOrWithBadValuesAreHandledWithoutGuessing()
    {
        using var project = new TempProject();
        project.Write(
            "Assets/a.png.meta",
            "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nTextureImporter:\n\n  platformSettings:\n  -\n    maxTextureSize: 9000 # comment\n    textureCompression: 1\n    overridden: 1\n  - buildTarget: Standalone\n    maxTextureSize: abc\n    textureCompression: x\n    noColon\n    overridden: 1\n    nested:\n      maxTextureSize: 99999\n  - buildTarget:\n  other: 1\n");
        var findings = AssetAuditor.Audit(project.Root, Limit2048);
        var single = Assert.Single(findings);
        Assert.Contains("platform unknown", single.Message, StringComparison.Ordinal);
    }

    [Property(MaxTest = 25)]
    public bool OnlyOverriddenOversizedNonDefaultBlocksAreReported(PositiveInt size, bool overridden)
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", Meta("Standalone", size.Get, 1, overridden));
        var count = AssetAuditor.Audit(project.Root, Limit2048).Count(f => f.Code == FindingCodes.TextureTooLarge);
        return count == (overridden && size.Get > 2048 ? 1 : 0);
    }
}
