using ReportTruth.Core;

namespace ReportTruth.GitHub;

public sealed record IssueRef(string Owner, string Repo, int Number, IReadOnlyList<string> Labels);

/// <param name="IsOwn">Written by a bot account, so it may be ours to update.</param>
public sealed record IssueComment(long Id, string Body, bool IsOwn);

public sealed record ActionConfig
{
    public string LabelPrefix { get; init; } = "reporttruth/";
    public bool AddLabels { get; init; } = true;
    public bool RequireReproLink { get; init; }
    public AskPolicy AskOn { get; init; } = AskPolicy.BlankFields;
    public bool DryRun { get; init; }
}

public abstract record PlannedAction;
public sealed record CreateComment(string Body) : PlannedAction;
public sealed record UpdateComment(long CommentId, string Body) : PlannedAction;
public sealed record AddLabels(IReadOnlyList<string> Labels) : PlannedAction;
public sealed record RemoveLabel(string Label) : PlannedAction;

/// <summary>
/// Decides what to do on GitHub. Pure, no network, so it is fully unit-tested.
/// Safety contract (D11, U1.4): the only actions that exist are commenting and labelling with
/// the tool's own prefix. There is no action type for closing, locking, deleting or editing the issue.
/// </summary>
public static class Planner
{
    public static readonly string ResolvedNote =
        Triage.CommentMarker + "\nThanks for the update. The information needed to look into this is now included.\n\n" +
        "<sub>Automated completeness check by ReportTruth. It does not judge whether the problem is real, " +
        "and it never closes issues. A maintainer decides.</sub>\n";

    public static IReadOnlyList<PlannedAction> Plan(TriageResult result, IssueRef issue, IReadOnlyList<IssueComment> comments, ActionConfig config)
    {
        var actions = new List<PlannedAction>();
        var existing = comments.FirstOrDefault(c => c.IsOwn && c.Body.StartsWith(Triage.CommentMarker, StringComparison.Ordinal));

        if (result.Comment is { } body)
        {
            if (existing is null) actions.Add(new CreateComment(body));
            else if (Normalize(existing.Body) != Normalize(body)) actions.Add(new UpdateComment(existing.Id, body));
        }
        else if (existing is not null && result.Verdict == Verdict.Complete && Normalize(existing.Body) != Normalize(ResolvedNote))
        {
            // Low noise (U1.7): never post a new "all good" comment; only resolve our own earlier ask.
            actions.Add(new UpdateComment(existing.Id, ResolvedNote));
        }

        if (config.AddLabels)
        {
            bool Own(string l) => l.StartsWith(config.LabelPrefix, StringComparison.Ordinal);
            var wanted = result.SuggestedLabels.Where(Own).ToList();
            var toAdd = wanted.Where(l => !issue.Labels.Contains(l)).ToList();
            if (toAdd.Count > 0) actions.Add(new AddLabels(toAdd));
            foreach (var l in issue.Labels.Where(Own).Where(l => !wanted.Contains(l)))
                actions.Add(new RemoveLabel(l));
        }
        return actions;
    }

    private static string Normalize(string s) => s.Replace("\r\n", "\n").Trim();
}
