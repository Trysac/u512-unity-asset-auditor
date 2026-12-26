namespace Trysac.UnityAssetAuditor;

/// <summary>Settings of <see cref="AssetAuditor.Audit"/>.</summary>
public sealed record AuditOptions
{
    /// <summary>Default largest allowed texture size.</summary>
    public const int DefaultMaxTextureSize = 2048;

    /// <summary>Default largest file that is read.</summary>
    public const long DefaultMaxFileBytes = 16L * 1024 * 1024;

    /// <summary>Default largest number of files that are audited.</summary>
    public const int DefaultMaxFiles = 200_000;

    /// <summary>Largest allowed value of maxTextureSize; larger values are findings.</summary>
    public int MaxTextureSize { get; init; } = DefaultMaxTextureSize;

    /// <summary>GUIDs (32 hexadecimal digits) that are never reported as broken references, e.g. package GUIDs.</summary>
    public IReadOnlyCollection<string> IgnoredGuids { get; init; } = [];

    /// <summary>
    /// Path of an ignore file (one GUID per line, # starts a comment). When null the file
    /// <see cref="AssetAuditor.DefaultIgnoreFileName"/> in the project root is used if it exists.
    /// </summary>
    public string? IgnoreFile { get; init; }

    /// <summary>Files larger than this many bytes are not read and are reported as skipped.</summary>
    public long MaxFileBytes { get; init; } = DefaultMaxFileBytes;

    /// <summary>More files than this under Assets make the audit fail with <see cref="ErrorCodes.TooManyFiles"/>.</summary>
    public int MaxFiles { get; init; } = DefaultMaxFiles;
}
