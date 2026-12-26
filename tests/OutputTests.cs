using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>JSON and text formatting.</summary>
public sealed class OutputTests
{
    private static List<Finding> Sample()
    {
        return
        [
            new Finding("TEXTURE_TOO_LARGE", "Assets/a.png.meta", 7, "too big"),
            new Finding("DUPLICATE_GUID", "Assets/b.meta", null, "say \"hi\""),
        ];
    }

    [Fact]
    public void WritesCompactJson()
    {
        const string expected = "{\"findings\":[{\"code\":\"TEXTURE_TOO_LARGE\",\"path\":\"Assets/a.png.meta\",\"line\":7,\"message\":\"too big\"},{\"code\":\"DUPLICATE_GUID\",\"path\":\"Assets/b.meta\",\"line\":null,\"message\":\"say \\\"hi\\\"\"}]}";
        Assert.Equal(expected, AssetAuditor.ToJson(Sample()));
    }

    [Fact]
    public void WritesEmptyJson()
    {
        Assert.Equal("{\"findings\":[]}", AssetAuditor.ToJson([]));
    }

    [Fact]
    public void WritesText()
    {
        const string expected = "Assets/a.png.meta:7 TEXTURE_TOO_LARGE too big\nAssets/b.meta DUPLICATE_GUID say \"hi\"\n2 findings\n";
        Assert.Equal(expected, AssetAuditor.ToText(Sample()));
    }

    [Fact]
    public void WritesTextForOneAndForNoFindings()
    {
        Assert.Equal("Assets/a.meta SKIPPED_BINARY x\n1 finding\n", AssetAuditor.ToText([new Finding("SKIPPED_BINARY", "Assets/a.meta", null, "x")]));
        Assert.Equal("no findings\n", AssetAuditor.ToText([]));
    }

    [Fact]
    public void RejectsNullFindings()
    {
        Assert.Throws<ArgumentNullException>(() => AssetAuditor.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AssetAuditor.ToText(null!));
    }
}
