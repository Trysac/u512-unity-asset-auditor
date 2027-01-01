using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Trysac.UnityAssetAuditor;

/// <summary>Builds the <c>tool-report.v1</c> (C5) JSON report from an audit result.</summary>
public static class ToolReport
{
    /// <summary>Value of the <c>tool</c> key.</summary>
    public const string ToolName = "unity-asset-auditor";

    /// <summary>Rule of the finding that reports a limit missing from the limits file.</summary>
    public const string NoLimitRule = "no-limit";

    private const int MaxTextLength = 300;
    private const int RegexTimeoutMilliseconds = 2000;

    private static readonly UTF8Encoding Utf8 = new(false);

    private static readonly Regex Sha256Pattern = new(
        @"\A[a-f0-9]{64}\z",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    /// <summary>The version written to <c>tool_version</c>.</summary>
    public static string ToolVersion { get; } = ReadVersion();

    /// <summary>Lowercase hexadecimal SHA-256 of bytes.</summary>
    /// <param name="data">The bytes.</param>
    /// <returns>64 hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    public static string Sha256Hex(byte[] data)
    {
        Guard.NotNull(data, nameof(data));
#if NET5_0_OR_GREATER
        var hash = SHA256.HashData(data);
#else
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(data);
#endif
        var builder = new StringBuilder(hash.Length * 2);
        foreach (var value in hash)
        {
            builder.Append(value.ToString("x2", CultureInfo.InvariantCulture));
        }
        return builder.ToString();
    }

    /// <summary>Severity of a finding code: <c>info</c>, <c>warning</c> or <c>error</c>.</summary>
    /// <param name="code">The finding code.</param>
    /// <returns>The severity; every code other than the skipped ones is an error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> is null.</exception>
    public static string Severity(string code)
    {
        Guard.NotNull(code, nameof(code));
        if (code == FindingCodes.SkippedBinary)
        {
            return "info";
        }
        if (code == FindingCodes.SkippedTooLarge)
        {
            return "warning";
        }
        return "error";
    }

    /// <summary>The verdict: not_measured without files, fail with an error finding, advisory with other findings, else pass.</summary>
    /// <param name="result">The audit result.</param>
    /// <returns>One of <c>pass</c>, <c>fail</c>, <c>advisory</c>, <c>not_measured</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static string Verdict(AuditResult result)
    {
        Guard.NotNull(result, nameof(result));
        if (result.FilesExamined == 0)
        {
            return "not_measured";
        }
        if (result.Findings.Any(f => Severity(f.Code) == "error"))
        {
            return "fail";
        }
        return result.Findings.Count > 0 ? "advisory" : "pass";
    }

    /// <summary>The process exit code of a verdict: 1 for fail, 3 for not_measured, else 0.</summary>
    /// <param name="result">The audit result.</param>
    /// <returns>0, 1 or 3.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static int ExitCode(AuditResult result)
    {
        var verdict = Verdict(result);
        if (verdict == "fail")
        {
            return 1;
        }
        return verdict == "not_measured" ? 3 : 0;
    }

    /// <summary>One-line readable summary, at most 200 characters.</summary>
    /// <param name="result">The audit result.</param>
    /// <returns>A line without line breaks.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static string Summary(AuditResult result)
    {
        var verdict = Verdict(result);
        if (verdict == "not_measured")
        {
            return "not_measured: the Assets folder has no asset";
        }
        var errors = result.Findings.Count(f => Severity(f.Code) == "error");
        return verdict + ": " + Counted(result.Findings.Count, "finding") + " (" + Counted(errors, "error") + ") in " + Counted(result.FilesExamined, "file");
    }

    /// <summary>Builds the report as compact JSON.</summary>
    /// <param name="result">The audit result.</param>
    /// <param name="configSha256">SHA-256 of the limits file or of the effective limits, 64 lowercase hexadecimal digits.</param>
    /// <param name="date">The report date.</param>
    /// <returns>A JSON document that follows <c>schemas/c5-tool-report.v1.schema.json</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="AssetAuditorException"><paramref name="configSha256"/> is malformed or a measure has an unsupported type.</exception>
    public static string Build(AuditResult result, string configSha256, DateTimeOffset date)
    {
        Guard.NotNull(result, nameof(result));
        Guard.NotNull(configSha256, nameof(configSha256));
        if (!Sha256Pattern.IsMatch(configSha256))
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "configSha256 must be 64 lowercase hexadecimal digits");
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteString("tool", ToolName);
            writer.WriteString("tool_version", ToolVersion);
            writer.WriteString("date", date.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            writer.WriteStartArray("inputs");
            foreach (var input in result.Inputs)
            {
                writer.WriteStartObject();
                writer.WriteString("path", Clip(input.Path, MaxTextLength));
                writer.WriteString("sha256", input.Sha256);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteString("config_sha256", configSha256);
            writer.WriteString("verdict", Verdict(result));
            writer.WriteStartArray("findings");
            for (var index = 0; index < result.Findings.Count; index++)
            {
                var finding = result.Findings[index];
                var measure = result.Measures[index];
                writer.WriteStartObject();
                writer.WriteString("rule", Clip(finding.Code, 120));
                writer.WriteString("severity", Severity(finding.Code));
                writer.WriteString("subject", Clip(finding.Path.Length == 0 ? "(none)" : finding.Path, MaxTextLength));
                WriteValue(writer, "value", measure.Value);
                WriteValue(writer, "limit", measure.Limit);
                writer.WriteString("message", Clip(finding.Message.Length == 0 ? finding.Code : finding.Message, MaxTextLength));
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteString("summary", Summary(result));
            writer.WriteEndObject();
        }
        return Utf8.GetString(stream.ToArray());
    }

    internal static string Clip(string text, int max)
    {
        if (text.Length <= max)
        {
            return text;
        }
        var length = max;
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }
        return text[..length];
    }

    private static string Counted(int count, string word)
    {
        return count.ToString(CultureInfo.InvariantCulture) + " " + word + (count == 1 ? string.Empty : "s");
    }

    private static void WriteValue(Utf8JsonWriter writer, string name, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNull(name);
                break;
            case string text:
                writer.WriteString(name, Clip(text, MaxTextLength));
                break;
            case long number:
                writer.WriteNumber(name, number);
                break;
            case int number:
                writer.WriteNumber(name, number);
                break;
            default:
                throw new AssetAuditorException(ErrorCodes.InvalidOptions, "a measure must be a long, an int, a string or null");
        }
    }

    private static string ReadVersion()
    {
        var assembly = typeof(ToolReport).Assembly;
        var raw = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "0.0.0";
        var plus = raw.IndexOf('+');
        if (plus >= 0)
        {
            raw = raw[..plus];
        }
        return raw.Length == 0 ? "0.0.0" : Clip(raw, 60);
    }
}
