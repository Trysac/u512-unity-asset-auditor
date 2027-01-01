using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Minimal JSON Schema checker for the keywords the C5 schema uses, plus repository path helpers.</summary>
internal static class SchemaValidator
{
    private static readonly Regex DateTimePattern = new(
        @"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})\z",
        RegexOptions.CultureInvariant);

    public static string RepositoryPath(string relative, [CallerFilePath] string source = "")
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", relative));
    }

    public static string LoadSchema()
    {
        return File.ReadAllText(RepositoryPath("schemas/c5-tool-report.v1.schema.json"));
    }

    public static List<string> Validate(string schemaJson, string instanceJson)
    {
        using var schema = JsonDocument.Parse(schemaJson);
        using var instance = JsonDocument.Parse(instanceJson);
        var errors = new List<string>();
        Check(schema.RootElement, instance.RootElement, "$", errors);
        return errors;
    }

    private static bool TypeMatches(string type, JsonElement value)
    {
        return type switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array,
            "string" => value.ValueKind == JsonValueKind.String,
            "number" => value.ValueKind == JsonValueKind.Number,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "null" => value.ValueKind == JsonValueKind.Null,
            _ => false,
        };
    }

    private static void Check(JsonElement schema, JsonElement value, string path, List<string> errors)
    {
        if (schema.TryGetProperty("type", out var type))
        {
            var names = type.ValueKind == JsonValueKind.Array
                ? type.EnumerateArray().Select(e => e.GetString()!).ToList()
                : new List<string> { type.GetString()! };
            if (!names.Exists(name => TypeMatches(name, value)))
            {
                errors.Add(path + ": wrong type");
                return;
            }
        }
        if (schema.TryGetProperty("enum", out var allowed) && !allowed.EnumerateArray().Any(e => e.GetRawText() == value.GetRawText()))
        {
            errors.Add(path + ": not in enum");
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            CheckString(schema, value.GetString()!, path, errors);
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            CheckObject(schema, value, path, errors);
        }
        else if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var items))
        {
            var index = 0;
            foreach (var element in value.EnumerateArray())
            {
                Check(items, element, path + "[" + index + "]", errors);
                index++;
            }
        }
    }

    private static void CheckString(JsonElement schema, string text, string path, List<string> errors)
    {
        if (schema.TryGetProperty("minLength", out var min) && text.Length < min.GetInt32())
        {
            errors.Add(path + ": too short");
        }
        if (schema.TryGetProperty("maxLength", out var max) && text.Length > max.GetInt32())
        {
            errors.Add(path + ": too long");
        }
        if (schema.TryGetProperty("pattern", out var pattern))
        {
            var source = pattern.GetString()!;
            var anchored = source.EndsWith('$') ? source[..^1] + @"\z" : source;
            if (!Regex.IsMatch(text, anchored, RegexOptions.CultureInvariant))
            {
                errors.Add(path + ": pattern mismatch");
            }
        }
        if (schema.TryGetProperty("format", out var format) && format.GetString() == "date-time" && !DateTimePattern.IsMatch(text))
        {
            errors.Add(path + ": not a date-time");
        }
    }

    private static void CheckObject(JsonElement schema, JsonElement value, string path, List<string> errors)
    {
        if (schema.TryGetProperty("required", out var required))
        {
            foreach (var name in required.EnumerateArray())
            {
                if (!value.TryGetProperty(name.GetString()!, out _))
                {
                    errors.Add(path + ": missing " + name.GetString());
                }
            }
        }
        var known = schema.TryGetProperty("properties", out var properties);
        var closed = schema.TryGetProperty("additionalProperties", out var additional) && additional.ValueKind == JsonValueKind.False;
        foreach (var member in value.EnumerateObject())
        {
            if (known && properties.TryGetProperty(member.Name, out var child))
            {
                Check(child, member.Value, path + "." + member.Name, errors);
            }
            else if (closed)
            {
                errors.Add(path + ": unexpected " + member.Name);
            }
        }
    }
}
