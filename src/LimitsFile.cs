using System.Text.Json;

namespace Trysac.UnityAssetAuditor;

/// <summary>Limits read from a limits file. A null limit means the file does not define it.</summary>
/// <param name="MaxTextureSize">The <c>max_texture_size</c> limit in pixels, or null when missing.</param>
/// <param name="Sha256">Lowercase hexadecimal SHA-256 of the file bytes.</param>
public sealed record LimitsConfig(int? MaxTextureSize, string Sha256);

/// <summary>Reads the limits file: a JSON object such as <c>{"max_texture_size": 2048}</c>.</summary>
public static class LimitsFile
{
    /// <summary>Key of the texture size limit.</summary>
    public const string MaxTextureSizeKey = "max_texture_size";

    private const string NotFound = "LIMITS_FILE_NOT_FOUND";
    private const string TooLarge = "LIMITS_FILE_TOO_LARGE";
    private const string Invalid = "INVALID_LIMITS_FILE";
    private const int MaxJsonDepth = 8;

    /// <summary>Reads and validates a limits file.</summary>
    /// <param name="path">Path of the file.</param>
    /// <param name="maxBytes">Largest accepted file size in bytes.</param>
    /// <returns>The limits and the SHA-256 of the file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="AssetAuditorException">The file is missing, too large, unreadable or not valid.</exception>
    public static LimitsConfig Load(string path, long maxBytes)
    {
        Guard.NotNull(path, nameof(path));
        if (!File.Exists(path))
        {
            throw new AssetAuditorException(NotFound, "limits file not found: " + ToolReport.Clip(path, 100));
        }

        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > maxBytes)
            {
                throw new AssetAuditorException(TooLarge, "limits file is larger than the file size limit");
            }
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AssetAuditorException(ErrorCodes.IoError, "cannot read limits file: " + ToolReport.Clip(path, 100), ex);
        }

        var hash = ToolReport.Sha256Hex(bytes);
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new AssetAuditorException(Invalid, "the limits file must be a JSON object");
            }
            if (!document.RootElement.TryGetProperty(MaxTextureSizeKey, out var element))
            {
                return new LimitsConfig(null, hash);
            }
            if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var size) || size <= 0)
            {
                throw new AssetAuditorException(Invalid, MaxTextureSizeKey + " must be a positive integer");
            }
            return new LimitsConfig(size, hash);
        }
        catch (JsonException ex)
        {
            throw new AssetAuditorException(Invalid, "the limits file is not valid JSON", ex);
        }
    }
}
