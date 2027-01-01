using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Texture findings.</summary>
public sealed class TextureAuditTests
{
    [Fact]
    public void FlagsATextureAboveTheDefaultLimit()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nTextureImporter:\n  maxTextureSize: 4096\n");
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("TEXTURE_TOO_LARGE", finding.Code);
        Assert.Equal("Assets/big.png.meta", finding.Path);
        Assert.Equal((int?)4, finding.Line);
    }

    [Fact]
    public void AcceptsATextureAtTheLimit()
    {
        using var project = new TempProject();
        project.Write("Assets/ok.png.meta", "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nTextureImporter:\n  maxTextureSize: 2048\n");
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void FlagsAnUncompressedTexture()
    {
        using var project = new TempProject();
        project.Write("Assets/raw.png.meta", "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nTextureImporter:\n  textureCompression: 0\n");
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("TEXTURE_UNCOMPRESSED", finding.Code);
        Assert.Equal((int?)4, finding.Line);
    }

    [Fact]
    public void ReadsPlatformSettingsLikeUnityWritesThem()
    {
        using var project = new TempProject();
        project.Write("Assets/both.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 0));
        var findings = AssetAuditor.Audit(project.Root);
        Assert.Equal(2, findings.Count);
        Assert.Equal("TEXTURE_TOO_LARGE", findings[0].Code);
        Assert.Equal((int?)7, findings[0].Line);
        Assert.Equal("TEXTURE_UNCOMPRESSED", findings[1].Code);
        Assert.Equal((int?)8, findings[1].Line);
    }

    [Fact]
    public void ReportsOneFindingPerFileForSeveralOversizedPlatforms()
    {
        using var project = new TempProject();
        project.Write(
            "Assets/multi.png.meta",
            "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nTextureImporter:\n  platformSettings:\n  - buildTarget: DefaultTexturePlatform\n    maxTextureSize: 4096\n  - buildTarget: Standalone\n    maxTextureSize: 8192\n");
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal((int?)6, finding.Line);
        Assert.Contains("4096", finding.Message, StringComparison.Ordinal);
        Assert.Contains("platform DefaultTexturePlatform", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IgnoresLinesThatOnlyLookLikeTextureSettings()
    {
        using var project = new TempProject();
        project.Write(
            "Assets/odd.png.meta",
            "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\nTextureImporter:\n  nonmaxTextureSize: 4096\n  maxTextureSize: 4096abc\n  textureCompression: 10\n  # maxTextureSize: 4096\n");
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void HonoursACustomLimit()
    {
        using var project = new TempProject();
        project.Write("Assets/a.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 2048, 1));
        project.Write("Assets/b.png.meta", Fixtures.TextureMeta(Fixtures.GuidB, 4096, 1));
        var strict = AssetAuditor.Audit(project.Root, new AuditOptions { MaxTextureSize = 1024 });
        Assert.Equal(2, strict.Count);
        var lenient = AssetAuditor.Audit(project.Root, new AuditOptions { MaxTextureSize = 4096 });
        Assert.Empty(lenient);
    }

    [Fact]
    public void ReadsAMetaThatStartsWithAByteOrderMark()
    {
        using var project = new TempProject();
        var bytes = new List<byte> { 0xEF, 0xBB, 0xBF };
        bytes.AddRange(System.Text.Encoding.UTF8.GetBytes(Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1)));
        project.WriteBytes("Assets/bom.png.meta", bytes.ToArray());
        Assert.Single(AssetAuditor.Audit(project.Root));
    }
}
