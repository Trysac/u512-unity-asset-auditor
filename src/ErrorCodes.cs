namespace Trysac.UnityAssetAuditor;

/// <summary>Codes of <see cref="AssetAuditorException"/>.</summary>
public static class ErrorCodes
{
    /// <summary>The project has no Assets folder.</summary>
    public const string NoAssetsFolder = "NO_ASSETS_FOLDER";

    /// <summary>An option has an invalid value.</summary>
    public const string InvalidOptions = "INVALID_OPTIONS";

    /// <summary>The explicitly named ignore file does not exist.</summary>
    public const string IgnoreFileNotFound = "IGNORE_FILE_NOT_FOUND";

    /// <summary>The ignore file has a line that is not a GUID.</summary>
    public const string InvalidIgnoreFile = "INVALID_IGNORE_FILE";

    /// <summary>The ignore file is larger than the file size limit.</summary>
    public const string IgnoreFileTooLarge = "IGNORE_FILE_TOO_LARGE";

    /// <summary>The project has more files than the file count limit.</summary>
    public const string TooManyFiles = "TOO_MANY_FILES";

    /// <summary>A file could not be read.</summary>
    public const string IoError = "IO_ERROR";
}

/// <summary>Codes of <see cref="Finding"/>.</summary>
public static class FindingCodes
{
    /// <summary>A texture importer limit is above the configured maximum.</summary>
    public const string TextureTooLarge = "TEXTURE_TOO_LARGE";

    /// <summary>A texture importer has compression turned off.</summary>
    public const string TextureUncompressed = "TEXTURE_UNCOMPRESSED";

    /// <summary>A GUID is referenced but no .meta file declares it.</summary>
    public const string BrokenReference = "BROKEN_REFERENCE";

    /// <summary>Two or more .meta files declare the same GUID.</summary>
    public const string DuplicateGuid = "DUPLICATE_GUID";

    /// <summary>A binary-serialized asset was not audited.</summary>
    public const string SkippedBinary = "SKIPPED_BINARY";

    /// <summary>A file above the size limit was not audited.</summary>
    public const string SkippedTooLarge = "SKIPPED_TOO_LARGE";
}
