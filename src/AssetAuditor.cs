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
    private const string DefaultPlatform = "DefaultTexturePlatform";

    private static readonly UTF8Encoding Utf8 = new(false);

    private static readonly string[] PackageRoots = ["Packages", "Library/PackageCache"];

    private static readonly EnumerationOptions WalkOptions = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
        ReturnSpecialDirectories = false,
    };

    // A package embedded as a link or junction directly under Packages is still a package for Unity.
    private static readonly EnumerationOptions LinkedPackageOptions = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        IgnoreInaccessible = false,
        ReturnSpecialDirectories = false,
    };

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

    private static readonly Regex MetaGuidLine = new(
        @"\Aguid:[ \t]*(?<g>[0-9a-fA-F]{32})[ \t]*(?:#.*)?\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    private static readonly Regex TextureSettingLine = new(
        @"\A\s*(?:-\s+)?(?<key>maxTextureSize|textureCompression):[ \t]*(?<value>-?[0-9]{1,18})[ \t]*\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    private static readonly Regex GuidReference = new(
        @"(?<![A-Za-z0-9_])guid:[ \t]*(?<g>[0-9a-fA-F]{32})(?![0-9a-fA-F])",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(RegexTimeoutMilliseconds));

    /// <summary>Audits the files under <c>Assets</c> of a Unity project.</summary>
    /// <param name="projectPath">Root folder of the project (the folder that contains Assets).</param>
    /// <param name="options">Settings; null means the defaults.</param>
    /// <returns>The findings ordered by path, then code, then line. The same project gives the same list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="projectPath"/> is null.</exception>
    /// <exception cref="AssetAuditorException">The project has no Assets folder, an option or the ignore file is invalid, a limit is exceeded or a file cannot be read.</exception>
    public static IReadOnlyList<Finding> Audit(string projectPath, AuditOptions? options = null)
    {
        return AuditProject(projectPath, options).Findings;
    }

    /// <summary>Audits a project and also returns the measures, the files read and the file count.</summary>
    /// <param name="projectPath">Root folder of the project (the folder that contains Assets).</param>
    /// <param name="options">Settings; null means the defaults.</param>
    /// <returns>The result; its findings are ordered by path, then code, then line.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="projectPath"/> is null.</exception>
    /// <exception cref="AssetAuditorException">The project has no Assets folder, an option or the ignore file is invalid, a limit is exceeded or a file cannot be read.</exception>
    public static AuditResult AuditProject(string projectPath, AuditOptions? options = null)
    {
        Guard.NotNull(projectPath, nameof(projectPath));
        var settings = options ?? new AuditOptions();
        ValidateOptions(settings);
        if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(Path.Combine(projectPath, "Assets")))
        {
            throw new AssetAuditorException(ErrorCodes.NoAssetsFolder, "no Assets folder in " + projectPath);
        }

        var projectRoot = Path.GetFullPath(projectPath);
        var inputs = new List<InputFile>();
        var ignored = LoadIgnoredGuids(projectRoot, settings, inputs);
        var files = ListFiles(projectRoot, settings);
        var entries = new List<Entry>();
        var declared = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var references = new List<Reference>();

        foreach (var file in files)
        {
            if (file.Path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                AuditMeta(file, settings, declared, entries, inputs);
            }
            else if (ReferenceExtensions.Contains(Path.GetExtension(file.Path)))
            {
                CollectReferences(file, settings, references, entries, inputs);
            }
        }

        var packageGuids = LoadPackageGuids(projectRoot, settings, entries);
        var metaSkipped = entries.Exists(e => e.Finding.Code == FindingCodes.SkippedTooLarge && e.Finding.Path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase));
        foreach (var reference in references)
        {
            if (metaSkipped || BuiltInGuids.Contains(reference.Guid) || ignored.Contains(reference.Guid) || declared.ContainsKey(reference.Guid) || packageGuids.Contains(reference.Guid))
            {
                continue;
            }
            Add(entries, FindingCodes.BrokenReference, reference.Path, reference.Line, "GUID " + reference.Guid + " is not declared by any .meta file", reference.Guid, null);
        }

        foreach (var entry in declared)
        {
            if (entry.Value.Count > 1)
            {
                Add(entries, FindingCodes.DuplicateGuid, entry.Value[0], null, DuplicateMessage(entry.Key, entry.Value), entry.Key, null);
            }
        }

        entries.Sort((left, right) => Compare(left.Finding, right.Finding));
        inputs.Sort((left, right) => string.CompareOrdinal(left.Path, right.Path));
        return new AuditResult(
            entries.Select(e => e.Finding).ToList().AsReadOnly(),
            entries.Select(e => e.Measure).ToList().AsReadOnly(),
            inputs.AsReadOnly(),
            files.Count);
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

    private static void Add(List<Entry> entries, string code, string path, int? line, string message, object? value, object? limit)
    {
        entries.Add(new Entry(new Finding(code, path, line, message), new Measure(value, limit)));
    }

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

    private static HashSet<string> LoadIgnoredGuids(string projectRoot, AuditOptions settings, List<InputFile> inputs)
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
            var bytes = File.ReadAllBytes(path);
            inputs.Add(new InputFile(isExplicit ? path : DefaultIgnoreFileName, ToolReport.Sha256Hex(bytes)));
            text = Decode(bytes);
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
        var files = new List<SourceFile>();
        try
        {
            foreach (var full in Walk(assetsDirectory))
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
    private static IEnumerable<string> Walk(string root, bool followFirstLevelLinks = false)
    {
        var pending = new Stack<(string Directory, int Depth)>();
        pending.Push((root, 0));
        while (pending.Count > 0)
        {
            var (directory, depth) = pending.Pop();
            foreach (var file in Directory.EnumerateFiles(directory, "*", WalkOptions))
            {
                yield return file;
            }
            if (depth >= MaxDirectoryDepth)
            {
                continue;
            }
            var childOptions = followFirstLevelLinks && depth == 0 ? LinkedPackageOptions : WalkOptions;
            foreach (var child in Directory.EnumerateDirectories(directory, "*", childOptions))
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

    private static HashSet<string> LoadPackageGuids(string projectRoot, AuditOptions settings, List<Entry> entries)
    {
        var guids = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;
        foreach (var root in PackageRoots)
        {
            var directory = Path.Combine(projectRoot, root);
            if (!Directory.Exists(directory))
            {
                continue;
            }
            try
            {
                foreach (var full in Walk(directory, followFirstLevelLinks: true))
                {
                    if (!full.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    count++;
                    if (count > settings.MaxFiles)
                    {
                        throw new AssetAuditorException(ErrorCodes.TooManyFiles, "more package .meta files than the limit of " + settings.MaxFiles.ToString(CultureInfo.InvariantCulture));
                    }
                    var file = new SourceFile(Path.GetRelativePath(projectRoot, full).Replace('\\', '/'), full);
                    var bytes = ReadBounded(file, settings.MaxFileBytes, null);
                    if (bytes is null)
                    {
                        entries.Add(SkippedTooLarge(file, settings));
                        continue;
                    }
                    using var reader = new StringReader(Decode(bytes));
                    while (reader.ReadLine() is { } line)
                    {
                        var match = MetaGuidLine.Match(line);
                        if (match.Success)
                        {
                            guids.Add(match.Groups["g"].Value.ToLowerInvariant());
                            break;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new AssetAuditorException(ErrorCodes.IoError, "cannot list " + root, ex);
            }
        }
        return guids;
    }

    private static byte[]? ReadBounded(SourceFile file, long maxBytes, List<InputFile>? inputs)
    {
        try
        {
            if (new FileInfo(file.FullPath).Length > maxBytes)
            {
                return null;
            }
            var bytes = File.ReadAllBytes(file.FullPath);
            inputs?.Add(new InputFile(file.Path, ToolReport.Sha256Hex(bytes)));
            return bytes;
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

    private static Entry SkippedTooLarge(SourceFile file, AuditOptions settings)
    {
        var message = "file is larger than " + settings.MaxFileBytes.ToString(CultureInfo.InvariantCulture) + " bytes, not audited";
        if (file.Path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
        {
            message += "; BROKEN_REFERENCE is not checked while a .meta file is skipped";
        }

        return new Entry(new Finding(FindingCodes.SkippedTooLarge, file.Path, null, message), new Measure(null, (long)settings.MaxFileBytes));
    }

    private static void AuditMeta(SourceFile file, AuditOptions settings, Dictionary<string, List<string>> declared, List<Entry> entries, List<InputFile> inputs)
    {
        var bytes = ReadBounded(file, settings.MaxFileBytes, inputs);
        if (bytes is null)
        {
            entries.Add(SkippedTooLarge(file, settings));
            return;
        }

        var lines = new List<string>();
        using (var reader = new StringReader(Decode(bytes)))
        {
            while (reader.ReadLine() is { } line)
            {
                lines.Add(line);
            }
        }

        foreach (var line in lines)
        {
            var guidMatch = MetaGuidLine.Match(line);
            if (guidMatch.Success)
            {
                var guid = guidMatch.Groups["g"].Value.ToLowerInvariant();
                if (!declared.TryGetValue(guid, out var paths))
                {
                    paths = [];
                    declared[guid] = paths;
                }
                paths.Add(file.Path);
                break;
            }
        }

        var blocks = ParsePlatformBlocks(lines);
        if (blocks.Exists(b => b.Target is not null))
        {
            AuditBlocks(file, settings, blocks, entries);
        }
        else
        {
            AuditFlat(file, settings, lines, entries);
        }
    }

    private static void AuditBlocks(SourceFile file, AuditOptions settings, List<PlatformBlock> blocks, List<Entry> entries)
    {
        foreach (var block in blocks)
        {
            var platform = block.Target ?? "unknown";
            if (block.Target != DefaultPlatform && !block.Overridden)
            {
                continue;
            }
            if (block.Size is { } size && size > settings.MaxTextureSize)
            {
                Add(
                    entries,
                    FindingCodes.TextureTooLarge,
                    file.Path,
                    block.SizeLine,
                    "maxTextureSize " + size.ToString(CultureInfo.InvariantCulture) + " exceeds the limit " + settings.MaxTextureSize.ToString(CultureInfo.InvariantCulture) + " on platform " + platform,
                    size,
                    (long)settings.MaxTextureSize);
            }
            if (block.Compression == 0)
            {
                Add(entries, FindingCodes.TextureUncompressed, file.Path, block.CompressionLine, "textureCompression is 0, the texture is not compressed on platform " + platform, 0L, null);
            }
        }
    }

    private static void AuditFlat(SourceFile file, AuditOptions settings, List<string> lines, List<Entry> entries)
    {
        int? oversizeLine = null;
        long oversize = 0;
        int? uncompressedLine = null;
        for (var index = 0; index < lines.Count; index++)
        {
            var setting = TextureSettingLine.Match(lines[index]);
            if (!setting.Success)
            {
                continue;
            }
            var lineNumber = index + 1;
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

        if (oversizeLine is not null)
        {
            Add(
                entries,
                FindingCodes.TextureTooLarge,
                file.Path,
                oversizeLine,
                "maxTextureSize " + oversize.ToString(CultureInfo.InvariantCulture) + " exceeds the limit " + settings.MaxTextureSize.ToString(CultureInfo.InvariantCulture),
                oversize,
                (long)settings.MaxTextureSize);
        }
        if (uncompressedLine is not null)
        {
            Add(entries, FindingCodes.TextureUncompressed, file.Path, uncompressedLine, "textureCompression is 0, the texture is not compressed", 0L, null);
        }
    }

    private static List<PlatformBlock> ParsePlatformBlocks(List<string> lines)
    {
        var blocks = new List<PlatformBlock>();
        PlatformBlock? current = null;
        var sectionIndent = -1;
        var itemIndent = -1;
        for (var index = 0; index < lines.Count; index++)
        {
            var trimmed = lines[index].Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }
            var indent = lines[index].Length - lines[index].TrimStart().Length;
            if (sectionIndent < 0)
            {
                if (trimmed == "platformSettings:")
                {
                    sectionIndent = indent;
                }
                continue;
            }

            var isItem = trimmed == "-" || trimmed.StartsWith("- ", StringComparison.Ordinal);
            if (indent < sectionIndent || (indent == sectionIndent && !isItem))
            {
                sectionIndent = -1;
                itemIndent = -1;
                current = null;
                continue;
            }
            if (isItem && (itemIndent < 0 || indent == itemIndent))
            {
                itemIndent = indent;
                current = new PlatformBlock();
                blocks.Add(current);
                ApplyKey(current, trimmed.Length > 1 ? trimmed[2..] : string.Empty, index + 1);
            }
            else if (current is not null && indent == itemIndent + 2)
            {
                ApplyKey(current, trimmed, index + 1);
            }
        }
        return blocks;
    }

    private static void ApplyKey(PlatformBlock block, string text, int lineNumber)
    {
        var colon = text.IndexOf(':');
        if (colon <= 0)
        {
            return;
        }
        var key = text[..colon].Trim();
        var value = text[(colon + 1)..];
        var hash = value.IndexOf('#');
        if (hash >= 0)
        {
            value = value[..hash];
        }
        value = value.Trim();
        if (key == "buildTarget")
        {
            block.Target = value.Length > 0 ? value : null;
        }
        else if (key == "overridden")
        {
            block.Overridden = value == "1";
        }
        else if (key == "maxTextureSize" && long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var size))
        {
            block.Size = size;
            block.SizeLine = lineNumber;
        }
        else if (key == "textureCompression" && long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var compression))
        {
            block.Compression = compression;
            block.CompressionLine = lineNumber;
        }
    }

    private static void CollectReferences(SourceFile file, AuditOptions settings, List<Reference> references, List<Entry> entries, List<InputFile> inputs)
    {
        var bytes = ReadBounded(file, settings.MaxFileBytes, inputs);
        if (bytes is null)
        {
            entries.Add(SkippedTooLarge(file, settings));
            return;
        }
        if (!IsYamlText(bytes))
        {
            Add(entries, FindingCodes.SkippedBinary, file.Path, null, "binary-serialized asset, not audited", null, null);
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

    private sealed record Entry(Finding Finding, Measure Measure);

    private readonly record struct Reference(string Path, int Line, string Guid);

    private sealed class PlatformBlock
    {
        public string? Target { get; set; }

        public bool Overridden { get; set; }

        public long? Size { get; set; }

        public int SizeLine { get; set; }

        public long? Compression { get; set; }

        public int CompressionLine { get; set; }
    }
}
