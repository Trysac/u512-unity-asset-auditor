using System.Globalization;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Hand-written Unity text-format fixtures.</summary>
internal static class Fixtures
{
    public const string GuidA = "0123456789abcdef0123456789abcdef";
    public const string GuidB = "fedcba9876543210fedcba9876543210";
    public const string GuidMissing = "11111111222222223333333344444444";
    public const string GuidMissingToo = "55555555666666667777777788888888";

    /// <summary>A texture .meta; maxTextureSize is on line 7 and textureCompression on line 8.</summary>
    public static string TextureMeta(string id, int maxSize, int compression)
    {
        return "fileFormatVersion: 2\n" +
            "guid: " + id + "\n" +
            "TextureImporter:\n" +
            "  platformSettings:\n" +
            "  - serializedVersion: 3\n" +
            "    buildTarget: DefaultTexturePlatform\n" +
            "    maxTextureSize: " + maxSize.ToString(CultureInfo.InvariantCulture) + "\n" +
            "    textureCompression: " + compression.ToString(CultureInfo.InvariantCulture) + "\n";
    }

    public static string PlainMeta(string id)
    {
        return "fileFormatVersion: 2\nguid: " + id + "\n";
    }

    /// <summary>A scene whose only reference is on line 5.</summary>
    public static string Scene(string id)
    {
        return "%YAML 1.1\n" +
            "%TAG !u! tag:unity3d.com,2011:\n" +
            "--- !u!114 &114\n" +
            "MonoBehaviour:\n" +
            "  m_Script: {fileID: 11500000, guid: " + id + ", type: 3}\n";
    }
}
