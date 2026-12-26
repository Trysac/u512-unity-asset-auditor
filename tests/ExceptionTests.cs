using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>The library error type.</summary>
public sealed class ExceptionTests
{
    [Fact]
    public void HasTheDefaultCode()
    {
        Assert.Equal("ASSET_AUDITOR_ERROR", new AssetAuditorException().Code);
        var error = new AssetAuditorException("boom");
        Assert.Equal("ASSET_AUDITOR_ERROR", error.Code);
        Assert.Equal("boom", error.Message);
    }

    [Fact]
    public void KeepsCodeMessageAndCause()
    {
        var cause = new InvalidOperationException("cause");
        var withDefault = new AssetAuditorException("boom", cause);
        Assert.Equal("ASSET_AUDITOR_ERROR", withDefault.Code);
        Assert.Same(cause, withDefault.InnerException);
        var withCode = new AssetAuditorException("X_CODE", "boom", cause);
        Assert.Equal("X_CODE", withCode.Code);
        Assert.Same(cause, withCode.InnerException);
        Assert.Equal("Y_CODE", new AssetAuditorException("Y_CODE", "boom").Code);
    }

    [Fact]
    public void CutsLongMessagesToTwoHundredCharacters()
    {
        var error = new AssetAuditorException("X_CODE", new string('a', 500));
        Assert.Equal(200, error.Message.Length);
        Assert.EndsWith("...", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LongProjectPathsStayWithinTheMessageLimit()
    {
        var error = Assert.Throws<AssetAuditorException>(() => AssetAuditor.Audit(new string('x', 400)));
        Assert.True(error.Message.Length <= 200);
    }
}
