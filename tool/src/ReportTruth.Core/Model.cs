namespace ReportTruth.Core;

/// <summary>An issue or report as submitted. Only text the reporter wrote, plus existing labels.</summary>
public sealed record IssueInput(string Title, string? Body, IReadOnlyList<string> Labels)
{
    public static IssueInput Of(string title, string? body, params string[] labels) => new(title, body, labels);
}

/// <summary>Documentation and Task (chores, refactors, CI, tests) are not checked, like features and questions.</summary>
public enum ReportKind { Bug, Security, Feature, Question, Documentation, Task, Unknown }

public enum FindingStatus { Present, Missing, Info }

/// <summary>
/// One check result. Every finding carries the evidence it is based on and a plain reason
/// (usability requirement U1.6: no black-box verdicts).
/// </summary>
public sealed record Finding(
    string Id,
    string Title,
    FindingStatus Status,
    bool Required,
    string Reason,
    string? Evidence = null,
    string? AskReporter = null);

public enum Verdict
{
    /// <summary>All required information is present. The tool stays silent.</summary>
    Complete,
    /// <summary>Some required information is missing. The tool asks for it.</summary>
    NeedsInfo,
    /// <summary>No usable content after removing template text.</summary>
    Empty,
    /// <summary>Not a bug or security report (feature request, question): no completeness checks.</summary>
    NotApplicable,
}

public sealed record TriageResult(
    ReportKind Kind,
    string KindReason,
    Verdict Verdict,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<string> SuggestedLabels,
    string? Comment)
{
    public IEnumerable<Finding> Missing => Findings.Where(f => f.Status == FindingStatus.Missing);
}
