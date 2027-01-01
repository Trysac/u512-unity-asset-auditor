using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Project files and documentation named by the acceptance criteria.</summary>
public sealed class BuildLiteralsTests
{
    [Fact]
    public void TheLibraryTargetsBothFrameworks()
    {
        var text = File.ReadAllText(SchemaValidator.RepositoryPath("src/Library.csproj"));
        Assert.Contains("netstandard2.1", text, StringComparison.Ordinal);
        Assert.Contains("net10.0", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheConsoleProjectBuildsWithoutTheOutputTypeProperty()
    {
        var text = File.ReadAllText(SchemaValidator.RepositoryPath("cli/Cli.csproj"));
        Assert.DoesNotContain("-p:OutputType=Exe", text, StringComparison.Ordinal);
        Assert.Contains("Exe", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLimitationsDocumentExists()
    {
        Assert.True(File.Exists(SchemaValidator.RepositoryPath("docs/LIMITATIONS.md")), "docs/LIMITATIONS.md");
    }
}
