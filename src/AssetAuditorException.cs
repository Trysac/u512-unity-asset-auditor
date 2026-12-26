namespace Trysac.UnityAssetAuditor;

/// <summary>Base error of the library. Every failure carries a stable machine-readable <see cref="Code"/>.</summary>
public sealed class AssetAuditorException : Exception
{
    /// <summary>Code used when no specific code is given.</summary>
    public const string DefaultCode = "ASSET_AUDITOR_ERROR";

    private const int MaxMessageLength = 200;

    /// <summary>Creates an error with the default code and message.</summary>
    public AssetAuditorException()
        : this(DefaultCode, "asset audit failed")
    {
    }

    /// <summary>Creates an error with the default code.</summary>
    /// <param name="message">Description; cut to 200 characters.</param>
    public AssetAuditorException(string message)
        : this(DefaultCode, message)
    {
    }

    /// <summary>Creates an error with the default code and a cause.</summary>
    /// <param name="message">Description; cut to 200 characters.</param>
    /// <param name="innerException">The cause.</param>
    public AssetAuditorException(string message, Exception innerException)
        : base(Truncate(message), innerException)
    {
        Code = DefaultCode;
    }

    /// <summary>Creates an error with a specific code.</summary>
    /// <param name="code">Stable machine-readable code, see <see cref="ErrorCodes"/>.</param>
    /// <param name="message">Description; cut to 200 characters.</param>
    public AssetAuditorException(string code, string message)
        : base(Truncate(message))
    {
        Code = code;
    }

    /// <summary>Creates an error with a specific code and a cause.</summary>
    /// <param name="code">Stable machine-readable code, see <see cref="ErrorCodes"/>.</param>
    /// <param name="message">Description; cut to 200 characters.</param>
    /// <param name="innerException">The cause.</param>
    public AssetAuditorException(string code, string message, Exception innerException)
        : base(Truncate(message), innerException)
    {
        Code = code;
    }

    /// <summary>Stable machine-readable code of the failure.</summary>
    public string Code { get; }

    private static string Truncate(string? message)
    {
        if (message is null)
        {
            return string.Empty;
        }
        return message.Length <= MaxMessageLength
            ? message
            : string.Concat(message.AsSpan(0, MaxMessageLength - 3), "...");
    }
}
