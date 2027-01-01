namespace Trysac.UnityAssetAuditor;

/// <summary>A file the audit read, with the SHA-256 of its bytes.</summary>
/// <param name="Path">Path relative to the project root, with forward slashes.</param>
/// <param name="Sha256">Lowercase hexadecimal SHA-256 of the file bytes.</param>
public sealed record InputFile(string Path, string Sha256);

/// <summary>The measured value and the limit behind one finding. Null means not measured or no limit.</summary>
/// <param name="Value">A <see cref="long"/>, an <see cref="int"/>, a string or null.</param>
/// <param name="Limit">A <see cref="long"/>, an <see cref="int"/>, a string or null.</param>
public sealed record Measure(object? Value, object? Limit);

/// <summary>The outcome of an audit: findings, one measure per finding, the files read and the file count.</summary>
public sealed class AuditResult
{
    /// <summary>Creates a result.</summary>
    /// <param name="findings">The findings in report order.</param>
    /// <param name="measures">One measure per finding, in the same order.</param>
    /// <param name="inputs">The files the audit read.</param>
    /// <param name="filesExamined">Number of files found under Assets.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="AssetAuditorException">The lists differ in length or the count is negative.</exception>
    public AuditResult(IReadOnlyList<Finding> findings, IReadOnlyList<Measure> measures, IReadOnlyList<InputFile> inputs, int filesExamined)
    {
        Guard.NotNull(findings, nameof(findings));
        Guard.NotNull(measures, nameof(measures));
        Guard.NotNull(inputs, nameof(inputs));
        if (findings.Count != measures.Count)
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "findings and measures must have the same length");
        }
        if (filesExamined < 0)
        {
            throw new AssetAuditorException(ErrorCodes.InvalidOptions, "filesExamined must not be negative");
        }
        Findings = findings;
        Measures = measures;
        Inputs = inputs;
        FilesExamined = filesExamined;
    }

    /// <summary>The findings in report order.</summary>
    public IReadOnlyList<Finding> Findings { get; }

    /// <summary>One measure per finding, in the same order.</summary>
    public IReadOnlyList<Measure> Measures { get; }

    /// <summary>The files the audit read, ordered by path.</summary>
    public IReadOnlyList<InputFile> Inputs { get; }

    /// <summary>Number of files found under Assets; zero means nothing was measured.</summary>
    public int FilesExamined { get; }

    /// <summary>Returns a copy with one more finding placed first.</summary>
    /// <param name="finding">The finding to add.</param>
    /// <param name="measure">Its measure.</param>
    /// <returns>A new result; this one is unchanged.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public AuditResult WithFinding(Finding finding, Measure measure)
    {
        Guard.NotNull(finding, nameof(finding));
        Guard.NotNull(measure, nameof(measure));
        var findings = new List<Finding>(Findings.Count + 1) { finding };
        findings.AddRange(Findings);
        var measures = new List<Measure>(Measures.Count + 1) { measure };
        measures.AddRange(Measures);
        return new AuditResult(findings, measures, Inputs, FilesExamined);
    }
}
