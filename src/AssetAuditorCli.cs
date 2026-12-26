using System.Globalization;

namespace Trysac.UnityAssetAuditor;

/// <summary>Command line of the library: <c>unity-asset-auditor &lt;path&gt; --format text|json</c>.</summary>
public static class AssetAuditorCli
{
    /// <summary>Exit code when the project has no findings.</summary>
    public const int ExitClean = 0;

    /// <summary>Exit code when the project has findings.</summary>
    public const int ExitFindings = 1;

    /// <summary>Exit code for a missing Assets folder, a bad argument or any other failure.</summary>
    public const int ExitError = 2;

    private const string Usage = "usage: unity-asset-auditor <path> [--format text|json] [--max-texture-size <pixels>] [--ignore-file <file>]\n";

    /// <summary>Runs the command.</summary>
    /// <param name="args">The command line arguments, without the program name.</param>
    /// <param name="output">Receives the report (or the help text).</param>
    /// <param name="error">Receives <c>error: ...</c> lines.</param>
    /// <returns>0 without findings, 1 with findings, 2 on an error.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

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

        var options = new AuditOptions
        {
            MaxTextureSize = parsed.MaxTextureSize ?? AuditOptions.DefaultMaxTextureSize,
            IgnoreFile = parsed.IgnoreFile,
        };
        try
        {
            var findings = AssetAuditor.Audit(path, options);
            output.Write(parsed.Json ? AssetAuditor.ToJson(findings) + "\n" : AssetAuditor.ToText(findings));
            return findings.Count == 0 ? ExitClean : ExitFindings;
        }
        catch (AssetAuditorException ex)
        {
            error.Write(ex.Code == ErrorCodes.NoAssetsFolder
                ? "error: no Assets folder in " + path + "\n"
                : "error: " + ex.Message + "\n");
            return ExitError;
        }
    }

    private static Parsed Parse(IReadOnlyList<string> args)
    {
        string? path = null;
        var json = false;
        int? maxTextureSize = null;
        string? ignoreFile = null;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg is "--help" or "-h")
            {
                return new Parsed(null, false, null, null, true, null);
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
            if (name is not ("--format" or "--max-texture-size" or "--ignore-file"))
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
            else
            {
                ignoreFile = value;
            }
        }

        if (path is null)
        {
            return Fail("missing project path");
        }
        return new Parsed(path, json, maxTextureSize, ignoreFile, false, null);
    }

    private static Parsed Fail(string message)
    {
        return new Parsed(null, false, null, null, false, message);
    }

    private static string Shorten(string text)
    {
        return text.Length <= 40 ? text : text[..40] + "...";
    }

    private sealed record Parsed(string? Path, bool Json, int? MaxTextureSize, string? IgnoreFile, bool Help, string? Error);
}
