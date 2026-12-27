using System.Globalization;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Reference, duplicate and skipped-file findings.</summary>
public sealed class ReferenceAuditTests
{
    [Theory]
    [InlineData(".unity")]
    [InlineData(".prefab")]
    [InlineData(".asset")]
    [InlineData(".mat")]
    public void FlagsAnUnknownGuidWithFileAndLine(string extension)
    {
        using var project = new TempProject();
        project.Write("Assets/thing" + extension, Fixtures.Scene(Fixtures.GuidMissing));
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("BROKEN_REFERENCE", finding.Code);
        Assert.Equal("Assets/thing" + extension, finding.Path);
        Assert.Equal((int?)5, finding.Line);
        Assert.Contains(Fixtures.GuidMissing, finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AcceptsAGuidDeclaredByAMetaFile()
    {
        using var project = new TempProject();
        project.Write("Assets/target.png.meta", Fixtures.PlainMeta(Fixtures.GuidA));
        project.Write("Assets/Main.unity", Fixtures.Scene(Fixtures.GuidA));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void MatchesGuidsRegardlessOfCase()
    {
        using var project = new TempProject();
        project.Write("Assets/target.png.meta", Fixtures.PlainMeta(Fixtures.GuidA));
        project.Write("Assets/Main.unity", Fixtures.Scene(Fixtures.GuidA.ToUpperInvariant()));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void IgnoresTheBuiltInGuids()
    {
        using var project = new TempProject();
        project.Write(
            "Assets/builtin.unity",
            "%YAML 1.1\n--- !u!1 &1\nGameObject:\n  a: {fileID: 10, guid: 0000000000000000e000000000000000, type: 0}\n  b: {fileID: 10, guid: 0000000000000000f000000000000000, type: 0}\n");
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void DoesNotMatchGuidsNextToOtherCharacters()
    {
        using var project = new TempProject();
        var longer = Fixtures.GuidMissing + "0";
        var shorter = Fixtures.GuidMissing[..31];
        project.Write(
            "Assets/odd.prefab",
            "%YAML 1.1\n  a: {guid: " + longer + "}\n  b: {guid: " + shorter + "}\n  c: {m_guid: " + Fixtures.GuidMissing + "}\n  d: {_guid: " + Fixtures.GuidMissing + "}\n");
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void ReportsEveryGuidOnALineOnceAndSortsThem()
    {
        using var project = new TempProject();
        project.Write(
            "Assets/two.prefab",
            "%YAML 1.1\n  a: {guid: " + Fixtures.GuidMissingToo + "} {guid: " + Fixtures.GuidMissing + "} {guid: " + Fixtures.GuidMissing + "}\n");
        var findings = AssetAuditor.Audit(project.Root);
        Assert.Equal(2, findings.Count);
        Assert.Contains(Fixtures.GuidMissing, findings[0].Message, StringComparison.Ordinal);
        Assert.Contains(Fixtures.GuidMissingToo, findings[1].Message, StringComparison.Ordinal);
        Assert.Equal(findings[0].Line, findings[1].Line);
    }

    [Fact]
    public void ReadsASceneThatStartsWithAByteOrderMark()
    {
        using var project = new TempProject();
        var bytes = new List<byte> { 0xEF, 0xBB, 0xBF };
        bytes.AddRange(System.Text.Encoding.UTF8.GetBytes(Fixtures.Scene(Fixtures.GuidMissing)));
        project.WriteBytes("Assets/bom.unity", bytes.ToArray());
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("BROKEN_REFERENCE", finding.Code);
    }

    [Fact]
    public void ChecksUppercaseExtensionsAndSkipsOtherFiles()
    {
        using var project = new TempProject();
        project.Write("Assets/Upper.PREFAB", Fixtures.Scene(Fixtures.GuidMissing));
        project.Write("Assets/notes.txt", Fixtures.Scene(Fixtures.GuidMissing));
        project.Write("Assets/Code.cs.txt", Fixtures.Scene(Fixtures.GuidMissing));
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("Assets/Upper.PREFAB", finding.Path);
    }

    [Fact]
    public void SkipsFilesOutsideAssetsAndHiddenFolders()
    {
        using var project = new TempProject();
        project.Write("Assets/keep.meta", Fixtures.PlainMeta(Fixtures.GuidA));
        project.Write("Library/cache.prefab", Fixtures.Scene(Fixtures.GuidMissing));
        project.Write("Assets/.hidden/x.prefab", Fixtures.Scene(Fixtures.GuidMissing));
        project.Write("Assets/Old~/y.prefab", Fixtures.Scene(Fixtures.GuidMissing));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void FlagsTwoMetaFilesWithTheSameGuid()
    {
        using var project = new TempProject();
        project.Write("Assets/two.png.meta", Fixtures.PlainMeta(Fixtures.GuidA));
        project.Write("Assets/one.png.meta", Fixtures.PlainMeta(Fixtures.GuidA.ToUpperInvariant()));
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("DUPLICATE_GUID", finding.Code);
        Assert.Equal("Assets/one.png.meta", finding.Path);
        Assert.Null(finding.Line);
        Assert.Contains("Assets/one.png.meta", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Assets/two.png.meta", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ListsAtMostFivePathsOfADuplicateGuid()
    {
        using var project = new TempProject();
        for (var i = 0; i < 7; i++)
        {
            project.Write("Assets/dup" + i.ToString(CultureInfo.InvariantCulture) + ".meta", Fixtures.PlainMeta(Fixtures.GuidA));
        }
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Contains("and 2 more", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Assets/dup4.meta", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Assets/dup6.meta", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsBinaryAssetsAsSkippedNeverAsClean()
    {
        using var project = new TempProject();
        project.WriteBytes("Assets/bin.unity", System.Text.Encoding.ASCII.GetBytes("UnityFS\0\u0005\0"));
        project.WriteBytes("Assets/empty.prefab", []);
        var findings = AssetAuditor.Audit(project.Root);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, f => Assert.Equal("SKIPPED_BINARY", f.Code));
    }

    [Fact]
    public void ReportsFilesAboveTheSizeLimitAsSkipped()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 1));
        project.Write("Assets/big.prefab", Fixtures.Scene(Fixtures.GuidMissing));
        var findings = AssetAuditor.Audit(project.Root, new AuditOptions { MaxFileBytes = 10 });
        Assert.Equal(2, findings.Count);
        Assert.All(findings, f => Assert.Equal("SKIPPED_TOO_LARGE", f.Code));
    }

    [Fact]
    public void SkippedOversizedMetaSaysBrokenReferencesAreNotChecked()
    {
        using var project = new TempProject();
        project.Write("Assets/big.png.meta", Fixtures.PlainMeta(Fixtures.GuidA) + "# " + new string('x', 1000) + "\n");
        project.Write("Assets/scene.unity", Fixtures.Scene(Fixtures.GuidMissing));
        var findings = AssetAuditor.Audit(project.Root, new AuditOptions { MaxFileBytes = 300 });
        var skipped = Assert.Single(findings);
        Assert.Equal("SKIPPED_TOO_LARGE", skipped.Code);
        Assert.Contains("BROKEN_REFERENCE is not checked", skipped.Message);
    }

    [Fact]
    public void OrdersFindingsByPathThenCode()
    {
        using var project = new TempProject();
        project.Write("Assets/b.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 0));
        project.Write("Assets/a.unity", Fixtures.Scene(Fixtures.GuidMissing));
        var actual = AssetAuditor.Audit(project.Root).Select(f => f.Path + "|" + f.Code).ToList();
        var expected = new List<string>
        {
            "Assets/a.unity|BROKEN_REFERENCE",
            "Assets/b.png.meta|TEXTURE_TOO_LARGE",
            "Assets/b.png.meta|TEXTURE_UNCOMPRESSED",
        };
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void GivesByteIdenticalJsonOnTwoRunsAndForAnyCreationOrder()
    {
        using var first = new TempProject();
        using var second = new TempProject();
        first.Write("Assets/b.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 0));
        first.Write("Assets/a.unity", Fixtures.Scene(Fixtures.GuidMissing));
        first.Write("Assets/c.meta", Fixtures.PlainMeta(Fixtures.GuidB));
        first.Write("Assets/d.meta", Fixtures.PlainMeta(Fixtures.GuidB));
        second.Write("Assets/d.meta", Fixtures.PlainMeta(Fixtures.GuidB));
        second.Write("Assets/c.meta", Fixtures.PlainMeta(Fixtures.GuidB));
        second.Write("Assets/a.unity", Fixtures.Scene(Fixtures.GuidMissing));
        second.Write("Assets/b.png.meta", Fixtures.TextureMeta(Fixtures.GuidA, 4096, 0));
        var run1 = AssetAuditor.ToJson(AssetAuditor.Audit(first.Root));
        var run2 = AssetAuditor.ToJson(AssetAuditor.Audit(first.Root));
        var run3 = AssetAuditor.ToJson(AssetAuditor.Audit(second.Root));
        Assert.Equal(run1, run2);
        Assert.Equal(run1, run3);
    }
}
