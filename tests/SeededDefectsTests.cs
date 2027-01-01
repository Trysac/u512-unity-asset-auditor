using System.Text.Json;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>
/// Reproduces the project that bench/SeedDefects.cs generates. The files below are handwritten with the
/// same names and settings; they were not exported from Unity. bench/expected.json is the contract.
/// </summary>
public sealed class SeededDefectsTests
{
    private const string Folder = "Assets/SeededDefects/";
    private const string PackageGuid = "f5f67c52d1564df5bacb1e3f4c3ee94e";
    private const string BrokenGuid = "deadbeefdeadbeefdeadbeefdeadbeef";

    private static string TextureMeta(string guid, string standaloneSize, string defaultCompression)
    {
        var text = "fileFormatVersion: 2\nguid: " + guid + "\nTextureImporter:\n  platformSettings:\n  - serializedVersion: 3\n    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 2048\n    textureCompression: " + defaultCompression + "\n    overridden: 0\n";
        if (standaloneSize.Length > 0)
        {
            text += "  - serializedVersion: 3\n    buildTarget: Standalone\n    maxTextureSize: " + standaloneSize + "\n    textureCompression: 1\n    overridden: 1\n";
        }
        return text;
    }

    private static string MaterialMeta(string guid)
    {
        return "fileFormatVersion: 2\nguid: " + guid + "\nNativeFormatImporter:\n  mainObjectFileID: 2100000\n";
    }

    private static string Material(string guid)
    {
        return "--- !u!21 &2100000\nMaterial:\n  m_Shader: {fileID: 4800000, guid: " + guid + ", type: 3}\n";
    }

    [Fact]
    public void TheHandwrittenProjectProducesExactlyTheExpectedFindings()
    {
        using var project = new TempProject();
        project.Write(Folder + "OversizedTexture.png.meta", TextureMeta("10000000000000000000000000000001", "8192", "1"));
        project.Write(Folder + "UncompressedTexture.png.meta", TextureMeta("10000000000000000000000000000002", string.Empty, "0"));
        project.Write(Folder + "DuplicateA.png.meta", TextureMeta("10000000000000000000000000000003", string.Empty, "1"));
        project.Write(Folder + "DuplicateB.png.meta", TextureMeta("10000000000000000000000000000003", string.Empty, "1"));
        project.Write(Folder + "BrokenReference.mat", Material(BrokenGuid));
        project.Write(Folder + "BrokenReference.mat.meta", MaterialMeta("10000000000000000000000000000004"));
        project.Write(Folder + "OfficialPackageReference.mat", Material(PackageGuid));
        project.Write(Folder + "OfficialPackageReference.mat.meta", MaterialMeta("10000000000000000000000000000005"));
        project.Write("Library/PackageCache/com.unity.ugui@2.0.0/Runtime/UI/Core/Image.cs.meta", "fileFormatVersion: 2\nguid: " + PackageGuid + "\n");

        using var expected = JsonDocument.Parse(File.ReadAllText(SchemaValidator.RepositoryPath("bench/expected.json")));
        var root = expected.RootElement;
        var maxSize = root.GetProperty("max_texture_size").GetInt32();
        var scope = root.GetProperty("scope").GetString()!;
        Assert.Equal(Folder, scope);

        var findings = AssetAuditor.Audit(project.Root, new AuditOptions { MaxTextureSize = maxSize })
            .Where(f => f.Path.StartsWith(scope, StringComparison.Ordinal))
            .ToList();
        var expectedFindings = root.GetProperty("findings").EnumerateArray().ToList();
        Assert.Equal(expectedFindings.Count, findings.Count);
        foreach (var item in expectedFindings)
        {
            var rule = item.GetProperty("rule").GetString();
            var path = item.GetProperty("path").GetString();
            var match = Assert.Single(findings, f => f.Code == rule && f.Path == path);
            if (item.TryGetProperty("platform", out var platform))
            {
                Assert.Contains("platform " + platform.GetString(), match.Message, StringComparison.Ordinal);
            }
        }
        foreach (var path in root.GetProperty("no_findings").EnumerateArray())
        {
            Assert.DoesNotContain(findings, f => f.Path == path.GetString());
        }
    }
}
