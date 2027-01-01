using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Trysac.UnityAssetAuditor;

/// <summary>Command line of the library: <c>unity-asset-auditor &lt;path&gt; --format text|json</c>.</summary>
public static class AssetAuditorCli
{
    /// <summary>Exit code for a pass or an advisory.</summary>
    public const int ExitClean = 0;

    /// <summary>Exit code when a finding has severity error.</summary>
    public const int ExitFindings = 1;

    /// <summary>Exit code for a usage or configuration error, including a missing Assets folder.</summary>
    public const int ExitError = 2;

    /// <summary>Exit code when Assets has no asset, so nothing was measured.</summary>
    public const int ExitNotMeasured = 3;

    private const string Usage = "usage: unity-asset-auditor <path> [--format text|json] [--max-texture-size <pixels>] [--ignore-file <file>] [--limits <file>]\n";

    /// <summary>Runs the command with the system clock.</summary>
    /// <param name="args">The command line arguments, without the program name.</param>
    /// <param name="output">Receives the report (or the help text).</param>
    /// <param name="error">Receives <c>error: ...</c> lines and, with <c>--format json</c>, the summary line.</param>
    /// <returns>0 for pass or advisory, 1 with an error finding, 2 on a usage or configuration error, 3 when nothing was measured.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        return Run(args, output, error, () => DateTimeOffset.UtcNow);
    }

    /// <summary>Runs the command with an injected clock.</summary>
    /// <param name="args">The command line arguments, without the program name.</param>
    /// <param name="output">Receives the report (or the help text).</param>
    /// <param name="error">Receives <c>error: ...</c> lines and, with <c>--format json</c>, the summary line.</param>
    /// <param name="clock">Gives the report date.</param>
    /// <returns>0 for pass or advisory, 1 with an error finding, 2 on a usage or configuration error, 3 when nothing was measured.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, Func<DateTimeOffset> clock)
    {
        Guard.NotNull(args, nameof(args));
        Guard.NotNull(output, nameof(output));
        Guard.NotNull(error, nameof(error));
        Guard.NotNull(clock, nameof(clock));

        var parsed = Parse(args);
        if (parsed.Help)
        {
            output.Write(Usage);
            return ExitClean;
        }
        var path = parsed.Path;
        if (parsed.Error is not null || path is null)
        {
            error.Write("error: " + parsed.Error + "\n");
            return ExitError;
        }

        try
        {
            var limits = parsed.Limits is null ? null : LimitsFile.Load(parsed.Limits, new AuditOptions().MaxFileBytes);
            var options = new AuditOptions
            {
                MaxTextureSize = parsed.MaxTextureSize ?? (limits is null ? AuditOptions.DefaultMaxTextureSize : limits.MaxTextureSize ?? int.MaxValue),
                IgnoreFile = parsed.IgnoreFile,
            };
            var missingLimit = limits is not null && parsed.MaxTextureSize is null && limits.MaxTextureSize is null;
            var result = AssetAuditor.AuditProject(path, options);
            if (missingLimit)
            {
                result = result.WithFinding(
                    new Finding(ToolReport.NoLimitRule, parsed.Limits ?? "limits file", null, LimitsFile.MaxTextureSizeKey + " is missing from the limits file, texture size was not checked"),
                    new Measure(null, null));
            }
            var config = limits?.Sha256 ?? ToolReport.Sha256Hex(Encoding.UTF8.GetBytes("{\"" + LimitsFile.MaxTextureSizeKey + "\":" + options.MaxTextureSize.ToString(CultureInfo.InvariantCulture) + "}"));

            if (parsed.Json)
            {
                output.Write(ToolReport.Build(result, config, clock()) + "\n");
                error.Write(ToolReport.Summary(result) + "\n");
            }
            else if (result.FilesExamined == 0)
            {
                output.Write(ToolReport.Summary(result) + "\n");
            }
            else
            {
                output.Write(AssetAuditor.ToText(result.Findings));
            }
            return ToolReport.ExitCode(result);
        }
        catch (AssetAuditorException ex)
        {
            error.Write(ex.Code == ErrorCodes.NoAssetsFolder
                ? "error: no Assets folder in " + path + "\n"
                : "error: " + ex.Message + "\n");
            return ExitError;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or RegexMatchTimeoutException)
        {
            error.Write("error: " + ex.GetType().Name + ": " + ex.Message + "\n");
            return ExitError;
        }
    }

    private static Parsed Parse(IReadOnlyList<string> args)
    {
        string? path = null;
        var json = false;
        int? maxTextureSize = null;
        string? ignoreFile = null;
        string? limitsFile = null;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg is "--help" or "-h")
            {
                return new Parsed(null, false, null, null, null, true, null);
            }
            if (arg.Length < 2 || arg[0] != '-')
            {
                if (path is not null)
                {
                    return Fail("only one project path is allowed");
                }
                path = arg;
                continue;
            }

            var name = arg;
            string? value = null;
            var equals = arg.IndexOf('=');
            if (equals > 0)
            {
                name = arg[..equals];
                value = arg[(equals + 1)..];
            }
            if (name is not ("--format" or "--max-texture-size" or "--ignore-file" or "--limits"))
            {
                return Fail("unknown option " + Shorten(name));
            }
            if (value is null)
            {
                if (i + 1 >= args.Count)
                {
                    return Fail(name + " needs a value");
                }
                i++;
                value = args[i];
                if (value.StartsWith("--", StringComparison.Ordinal))
                {
                    return Fail(name + " needs a value");
                }
            }

            if (name == "--format")
            {
                if (value is "json")
                {
                    json = true;
                }
                else if (value is "text")
                {
                    json = false;
                }
                else
                {
                    return Fail("--format must be text or json");
                }
            }
            else if (name == "--max-texture-size")
            {
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size <= 0)
                {
                    return Fail("--max-texture-size must be a positive integer");
                }
                maxTextureSize = size;
            }
            else if (name == "--limits")
            {
                limitsFile = value;
            }
            else
            {
                ignoreFile = value;
            }
        }

        if (path is null)
        {
            return Fail("missing project path");
        }
        return new Parsed(path, json, maxTextureSize, ignoreFile, limitsFile, false, null);
    }

    private static Parsed Fail(string message)
    {
        return new Parsed(null, false, null, null, null, false, message);
    }

    private static string Shorten(string text)
    {
        return text.Length <= 40 ? text : text[..40] + "...";
    }

    private sealed record Parsed(string? Path, bool Json, int? MaxTextureSize, string? IgnoreFile, string? Limits, bool Help, string? Error);
}
