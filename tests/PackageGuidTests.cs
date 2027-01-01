using System.Diagnostics;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>GUID resolution through Packages and Library/PackageCache. The fixtures are handwritten.</summary>
public sealed class PackageGuidTests
{
    private const string PackageGuid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string CacheGuid = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string MissingGuid = "cccccccccccccccccccccccccccccccc";

    private static string Material(string guid)
    {
        return "m_Shader: {fileID: 1, guid: " + guid + ", type: 3}\n";
    }

    private static string Meta(string guid)
    {
        return "fileFormatVersion: 2\nguid: " + guid + "\n";
    }

    [Fact]
    public void AGuidDeclaredInPackagesIsNotBroken()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", Material(PackageGuid));
        project.Write("Packages/com.example.pkg/Runtime/A.cs.meta", Meta(PackageGuid));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void AGuidDeclaredInLibraryPackageCacheIsNotBroken()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", Material(CacheGuid));
        project.Write("Library/PackageCache/com.unity.ugui@2.0.0/Runtime/UI/Core/Image.cs.meta", Meta(CacheGuid));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void AGuidDeclaredInALinkedPackageIsNotBroken()
    {
        using var project = new TempProject();
        using var shared = new TempProject();
        project.Write("Assets/a.mat", Material(PackageGuid));
        project.Write("Packages/manifest.json", "{}");
        shared.Write("Runtime/A.cs.meta", Meta(PackageGuid));
        var link = Path.Combine(project.Root, "Packages", "com.example.linked");
        CreateDirectoryLink(link, shared.Root);
        try
        {
            Assert.Empty(AssetAuditor.Audit(project.Root));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    // A junction needs no privilege on Windows; a symbolic link does.
    private static void CreateDirectoryLink(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }
        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "/c", "mklink", "/J", link, target })
        {
            start.ArgumentList.Add(argument);
        }
        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public void AnUnknownGuidIsStillABrokenReference()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", Material(MissingGuid));
        project.Write("Packages/com.example.pkg/Runtime/A.cs.meta", Meta(PackageGuid));
        var finding = Assert.Single(AssetAuditor.Audit(project.Root));
        Assert.Equal("BROKEN_REFERENCE", finding.Code);
        Assert.Equal(1, finding.Line);
    }

    [Fact]
    public void BuiltInGuidsAreNotBroken()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", Material("0000000000000000e000000000000000"));
        Assert.Empty(AssetAuditor.Audit(project.Root));
    }

    [Fact]
    public void APackageMetaOverTheSizeLimitIsReportedAndBlocksTheBrokenReferenceCheck()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", Material(MissingGuid));
        project.Write("Packages/com.example.pkg/Big.cs.meta", Meta(PackageGuid) + new string('x', 300) + "\n");
        var findings = AssetAuditor.Audit(project.Root, new AuditOptions { MaxFileBytes = 100 });
        var single = Assert.Single(findings);
        Assert.Equal(FindingCodes.SkippedTooLarge, single.Code);
        Assert.Equal("Packages/com.example.pkg/Big.cs.meta", single.Path);
    }

    [Fact]
    public void TooManyPackageMetaFilesFailWithATypedError()
    {
        using var project = new TempProject();
        project.Write("Assets/a.mat", Material(MissingGuid));
        project.Write("Packages/com.example.pkg/A.cs.meta", Meta(PackageGuid));
        project.Write("Packages/com.example.pkg/B.cs.meta", Meta(CacheGuid));
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(project.Root, new AuditOptions { MaxFiles = 1 }));
        Assert.Equal(ErrorCodes.TooManyFiles, error.Code);
    }
}
