namespace Trysac.UnityAssetAuditor;

/// <summary>One result of an audit.</summary>
/// <param name="Code">Stable machine-readable code, see <see cref="FindingCodes"/>.</param>
/// <param name="Path">Path of the file relative to the project root, with forward slashes.</param>
/// <param name="Line">1-based line in the file, or null when the finding concerns the whole file.</param>
/// <param name="Message">Human-readable description.</param>
public sealed record Finding(string Code, string Path, int? Line, string Message);
