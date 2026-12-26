using System.Text;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>A throw-away project folder under the system temp folder.</summary>
internal sealed class TempProject : IDisposable
{
    private static readonly UTF8Encoding Utf8 = new(false);

    public TempProject()
    {
        Root = Path.Combine(Path.GetTempPath(), "uaa-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public void Write(string relativePath, string content)
    {
        WriteBytes(relativePath, Utf8.GetBytes(content));
    }

    public void WriteBytes(string relativePath, byte[] content)
    {
        var full = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, true);
        }
    }
}
