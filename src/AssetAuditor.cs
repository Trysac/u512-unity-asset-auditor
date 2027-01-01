using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Trysac.UnityAssetAuditor;

/// <summary>Audits a Unity project from its text files, without the Unity editor.</summary>
public static class AssetAuditor
{
    /// <summary>Name of the ignore file looked up in the project root.</summary>
    public const string DefaultIgnoreFileName = ".unity-asset-auditor-ignore";

    private const int MaxDirectoryDepth = 64;
    private const int MaxListedPaths = 5;
    private const int RegexTimeoutMilliseconds = 2000;

    private static readonly UTF8Encoding Utf8 = new(false);

    private static readonly HashSet<string> BuiltInGuids = new(StringComparer.Ordinal)
    {
        "0000000000000000e000000000000000",
        "0000000000000000f000000000000000",
    };

    private static readonly HashSet<string> ReferenceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".unity",
        ".prefab",
        ".asset",
        ".mat",
    };

    /// <summary>Audits the files under <c>Assets</c> of a Unity project.</summary>
    /// <param name="projectPath">Root folder of the project (the folder that contains Assets).</param>
    /// <param name="options">Settings; null means the defaults.</param>
    /// <returns>The findings ordered by path, then code, then line. The same project gives the same list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="projectPath"/> is null.</exception>
    /// <exception cref="AssetAuditorException">The project has no Assets folder, an option or the ignore file is invalid, a limit is exceeded or a file cannot be read.</exception>
    public static IReadOnlyList<Finding> Audit(string projectPath, AuditOptions? options = null)
    {
        Guard.NotNull(projectPath, nameof(projectPath));
        var settings = options ?? new AuditOptions();
        ValidateOptions(settings);
        if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(Path.Combine(projectPath, "Assets")))
        {
            throw new AssetAuditorException(ErrorCodes.NoAssetsFolder, "no Assets folder in " + projectPath);
        }

        var projectRoot = Path.GetFullPath(projectPath);
        var ignored = LoadIgnoredGuids(projectRoot, settings);
        var files = ListFiles(projectRoot, settings);
        var findings = new List<Finding>();
        var declared = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var references = new List<Reference>();

        foreach (var file in files)
        {
            if (file.Path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                AuditMeta(file, settings, declared, findings);
            }
            else if (ReferenceExtensions.Contains(Path.GetExtension(file.Path)))
            {
                CollectReferences(file, settings, references, findings);
            }
        }

        var metaSkipped = findings.Exists(f => f.Code == FindingCodes.SkippedTooLarge && f.Path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase));
        foreach (var reference in references)
        {
            if (metaSkipped || BuiltInGuids.Contains(reference.Guid) || ignored.Contains(reference.Guid) || declared.ContainsKey(reference.Guid))
            {
                continue;
            }
            findings.Add(new Finding(
                FindingCodes.BrokenReference,
                reference.Path,
                reference.Line,
                "GUID " + reference.Guid + " is not declared by any .meta file"));
        }

        foreach (var entry in declared)
        {
            if (entry.Value.Count > 1)
            {
                findings.Add(new Finding(FindingCodes.DuplicateGuid, entry.Value[0], null, DuplicateMessage(entry.Key, entry.Value)));
            }
        }

        findings.Sort(Compare);
        return findings.AsReadOnly();
    }

    /// <summary>Formats findings as compact JSON: <c>{"findings":[{"code":...,"path":...,"line":...,"message":...}]}</c>.</summary>
    /// <param name="findings">The findings, in the order to write.</param>
    /// <returns>A JSON document; the same findings always give the same text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="findings"/> is null.</exception>
    public static string ToJson(IEnumerable<Finding> findings)
    {
        Guard.NotNull(findings, nameof(findings));
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("findings");
            foreach (var finding in findings)
            {
                writer.WriteStartObject();
                writer.WriteString("code", finding.Code);
                writer.WriteString("path", finding.Path);
                if (finding.Line is { } line)
                {
                    writer.WriteNumber("line", line);
                }
                else
                {
                    writer.WriteNull("line");
                }
                writer.WriteString("message", finding.Message);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Utf8.GetString(stream.ToArray());
    }

    /// <summary>Formats findings as text, one line per finding followed by a count line.</summary>
    /// <param name="findings">The findings, in the order to write.</param>
    /// <returns>Lines of the form <c>path:line CODE message</c>, each ending with a line feed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="findings"/> is null.</exception>
    public static string ToText(IEnumerable<Finding> findings)
    {
        Guard.NotNull(findings, nameof(findings));
        var builder = new StringBuilder();
        var count = 0;
        foreach (var finding in findings)
        {
            count++;
            builder.Append(finding.Path);
            if (finding.Line is { } line)
            {
                builder.Append(':').Append(line.ToString(CultureInfo.InvariantCulture));
            }
            builder.Append(' ').Append(finding.Code).Append(' ').Append(finding.Message).Append('\n');
        }
        if (count == 0)
        {
            return "no findings\n";
        }
        builder.Append(count.ToString(CultureInfo.InvariantCulture)).Append(count == 1 ? " finding\n" : " findings\n");
        return builder.ToString();
    }

    private static readonly Regex MetaGuidLine = new(
        @"^guid:[ \t]*(?<g>[0-9a-fA-F]{32})[ \t]*(?:#.*)?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    private static readonly Regex TextureSettingLine = new(
        @"^\s*(?:-\s+)?(?<key>maxTextureSize|textureCompression):[ \t]*(?<value>-?[0-9]{1,18})[ \t]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    private static readonly Regex GuidReference = new(
        @"(?<![A-Za-z0-9_])guid:[ \t]*(?<g>[0-9a-fA-F]{32})(?![0-9a-fA-F])",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    private static void ValidateOptions(AuditOptions settings)
    {
        if (settings.MaxTextureSize <= 0)
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "MaxTextureSize must be positive");
        }
        if (settings.MaxFileBytes <= 0)
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "MaxFileBytes must be positive");
        }
        if (settings.MaxFiles <= 0)
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "MaxFiles must be positive");
        }
        if (settings.IgnoredGuids is null)
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "IgnoredGuids must not be null");
        }
    }

    private static bool TryNormalizeGuid(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (value is null || value.Length != 32)
        {
            return false;
        }
        foreach (var character in value)
        {
            if (!Uri.IsHexDigit(character))
            {
                return false;
            }
        }
        normalized = value.ToLowerInvariant();
        return true;
    }

    private static HashSet<string> LoadIgnoredGuids(string projectRoot, AuditOptions settings)
    {
        var ignored = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in settings.IgnoredGuids)
        {
            if (!TryNormalizeGuid(entry, out var normalized))
            {
                throw new AssetAuditorException(ErrorCodes.InvalidOptions, "IgnoredGuids has a value that is not a 32-digit hexadecimal GUID");
            }
            ignored.Add(normalized);
        }

        var isExplicit = settings.IgnoreFile is not null;
        var path = settings.IgnoreFile ?? Path.Combine(projectRoot, DefaultIgnoreFileName);
        if (!File.Exists(path))
        {
            if (isExplicit)
            {
                throw new AssetAuditorException(ErrorCodes.IgnoreFileNotFound, "ignore file not found: " + path);
            }
            return ignored;
        }

        string text;
        try
        {
            if (new FileInfo(path).Length > settings.MaxFileBytes)
            {
                throw new AssetAuditorException(ErrorCodes.IgnoreFileTooLarge, "ignore file is larger than the file size limit: " + path);
            }
            text = File.ReadAllText(path, Utf8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AssetAuditorException(ErrorCodes.IoError, "cannot read ignore file: " + path, ex);
        }

        using var reader = new StringReader(text);
        var lineNumber = 0;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            var hash = line.IndexOf('#');
            var content = (hash >= 0 ? line[..hash] : line).Trim();
            if (content.Length == 0)
            {
                continue;
            }
            if (!TryNormalizeGuid(content, out var normalized))
            {
                throw new AssetAuditorException(
                    ErrorCodes.InvalidIgnoreFile,
                    "line " + lineNumber.ToString(CultureInfo.InvariantCulture) + " of the ignore file is not a 32-digit hexadecimal GUID");
            }
            ignored.Add(normalized);
        }
        return ignored;
    }

    private static List<SourceFile> ListFiles(string projectRoot, AuditOptions settings)
    {
        var assetsDirectory = Path.Combine(projectRoot, "Assets");
        var enumeration = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
            ReturnSpecialDirectories = false,
        };
        var files = new List<SourceFile>();
        try
        {
            foreach (var full in Walk(assetsDirectory, enumeration))
            {
                var relative = Path.GetRelativePath(projectRoot, full).Replace('\\', '/');
                if (IsHiddenByUnity(relative))
                {
                    continue;
                }
                if (files.Count >= settings.MaxFiles)
                {
                    throw new AssetAuditorException(ErrorCodes.TooManyFiles, "more files than the limit of " + settings.MaxFiles.ToString(CultureInfo.InvariantCulture));
                }
                files.Add(new SourceFile(relative, full));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AssetAuditorException(ErrorCodes.IoError, "cannot list the Assets folder", ex);
        }
        files.Sort((left, right) => string.CompareOrdinal(left.Path, right.Path));
        return files;
    }

    // EnumerationOptions.MaxRecursionDepth does not exist in netstandard2.1, so the depth limit is applied here.
    private static IEnumerable<string> Walk(string root, EnumerationOptions enumeration)
    {
        var pending = new Stack<(string Directory, int Depth)>();
        pending.Push((root, 0));
        while (pending.Count > 0)
        {
            var (directory, depth) = pending.Pop();
            foreach (var file in Directory.EnumerateFiles(directory, "*", enumeration))
            {
                yield return file;
            }
            if (depth >= MaxDirectoryDepth)
            {
                continue;
            }
            foreach (var child in Directory.EnumerateDirectories(directory, "*", enumeration))
            {
                pending.Push((child, depth + 1));
            }
        }
    }

    private static bool IsHiddenByUnity(string relative)
    {
        var segments = relative.Split('/');
        for (var i = 1; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length > 0 && (segment[0] == '.' || segment[^1] == '~'))
            {
                return true;
            }
        }
        return false;
    }

    private static byte[]? ReadBounded(SourceFile file, long maxBytes)
    {
        try
        {
            if (new FileInfo(file.FullPath).Length > maxBytes)
            {
                return null;
            }
            return File.ReadAllBytes(file.FullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AssetAuditorException(ErrorCodes.IoError, "cannot read " + file.Path, ex);
        }
    }

    private static string Decode(byte[] bytes)
    {
        var offset = BomLength(bytes);
        return Utf8.GetString(bytes, offset, bytes.Length - offset);
    }

    private static int BomLength(byte[] bytes)
    {
        return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
    }

    private static bool IsYamlText(byte[] bytes)
    {
        var span = bytes.AsSpan(BomLength(bytes));
        if (span.IsEmpty || span.IndexOf((byte)0) >= 0)
        {
            return false;
        }
        try
        {
            _ = new UTF8Encoding(false, true).GetCharCount(span);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static Finding SkippedTooLarge(SourceFile file, AuditOptions settings)
    {
        var message = "file is larger than " + settings.MaxFileBytes.ToString(CultureInfo.InvariantCulture) + " bytes, not audited";
        if (file.Path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
        {
            message += "; BROKEN_REFERENCE is not checked while a .meta file is skipped";
        }

        return new Finding(FindingCodes.SkippedTooLarge, file.Path, null, message);
    }

    private static void AuditMeta(SourceFile file, AuditOptions settings, Dictionary<string, List<string>> declared, List<Finding> findings)
    {
        var bytes = ReadBounded(file, settings.MaxFileBytes);
        if (bytes is null)
        {
            findings.Add(SkippedTooLarge(file, settings));
            return;
        }

        string? declaredGuid = null;
        int? oversizeLine = null;
        long oversize = 0;
        int? uncompressedLine = null;
        var lineNumber = 0;
        using var reader = new StringReader(Decode(bytes));
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (declaredGuid is null)
            {
                var guidMatch = MetaGuidLine.Match(line);
                if (guidMatch.Success)
                {
                    declaredGuid = guidMatch.Groups["g"].Value.ToLowerInvariant();
                    continue;
                }
            }

            var setting = TextureSettingLine.Match(line);
            if (!setting.Success)
            {
                continue;
            }
            var value = long.Parse(setting.Groups["value"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            if (setting.Groups["key"].Value == "maxTextureSize")
            {
                if (value > settings.MaxTextureSize)
                {
                    oversizeLine ??= lineNumber;
                    oversize = Math.Max(oversize, value);
                }
            }
            else if (value == 0)
            {
                uncompressedLine ??= lineNumber;
            }
        }

        if (declaredGuid is not null)
        {
            if (!declared.TryGetValue(declaredGuid, out var paths))
            {
                paths = [];
                declared[declaredGuid] = paths;
            }
            paths.Add(file.Path);
        }
        if (oversizeLine is not null)
        {
            findings.Add(new Finding(
                FindingCodes.TextureTooLarge,
                file.Path,
                oversizeLine,
                "maxTextureSize " + oversize.ToString(CultureInfo.InvariantCulture) + " exceeds the limit " + settings.MaxTextureSize.ToString(CultureInfo.InvariantCulture)));
        }
        if (uncompressedLine is not null)
        {
            findings.Add(new Finding(FindingCodes.TextureUncompressed, file.Path, uncompressedLine, "textureCompression is 0, the texture is not compressed"));
        }
    }

    private static void CollectReferences(SourceFile file, AuditOptions settings, List<Reference> references, List<Finding> findings)
    {
        var bytes = ReadBounded(file, settings.MaxFileBytes);
        if (bytes is null)
        {
            findings.Add(SkippedTooLarge(file, settings));
            return;
        }
        if (!IsYamlText(bytes))
        {
            findings.Add(new Finding(FindingCodes.SkippedBinary, file.Path, null, "binary-serialized asset, not audited"));
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var lineNumber = 0;
        using var reader = new StringReader(Decode(bytes));
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (!line.Contains("guid:", StringComparison.Ordinal))
            {
                continue;
            }
            seen.Clear();
            foreach (Match match in GuidReference.Matches(line))
            {
                var found = match.Groups["g"].Value.ToLowerInvariant();
                if (seen.Add(found))
                {
                    references.Add(new Reference(file.Path, lineNumber, found));
                }
            }
        }
    }

    private static string DuplicateMessage(string id, List<string> paths)
    {
        var listed = string.Join(", ", paths.Take(MaxListedPaths));
        var more = paths.Count - MaxListedPaths;
        var suffix = more > 0 ? " and " + more.ToString(CultureInfo.InvariantCulture) + " more" : string.Empty;
        return "GUID " + id + " is declared by " + listed + suffix;
    }

    private static int Compare(Finding left, Finding right)
    {
        var result = string.CompareOrdinal(left.Path, right.Path);
        if (result != 0)
        {
            return result;
        }
        result = string.CompareOrdinal(left.Code, right.Code);
        if (result != 0)
        {
            return result;
        }
        result = Nullable.Compare(left.Line, right.Line);
        if (result != 0)
        {
            return result;
        }
        return string.CompareOrdinal(left.Message, right.Message);
    }

    private sealed record SourceFile(string Path, string FullPath);

    private readonly record struct Reference(string Path, int Line, string Guid);
}
