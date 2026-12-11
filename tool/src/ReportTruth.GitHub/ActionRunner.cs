using System.Text.Json.Nodes;
using ReportTruth.Core;

namespace ReportTruth.GitHub;

/// <summary>
/// Runs ReportTruth as a GitHub Action: reads the event, triages the issue, and applies the
/// planned comment and label changes. Reads GitHub's standard environment variables.
/// </summary>
public sealed class ActionRunner(Func<string, string?> env, TextWriter log, Func<string, IIssueApi>? apiFactory = null)
{
    private static readonly string[] HandledActions = ["opened", "edited", "reopened"];

    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var eventName = env("GITHUB_EVENT_NAME");
        var eventPath = env("GITHUB_EVENT_PATH");
        if (eventName != "issues" || string.IsNullOrEmpty(eventPath))
        {
            log.WriteLine($"ReportTruth: nothing to do for event '{eventName}'. Trigger it on `issues: [opened, edited, reopened]`.");
            return 0;
        }

        var payload = JsonNode.Parse(await File.ReadAllTextAsync(eventPath, ct))!.AsObject();
        var action = payload["action"]?.GetValue<string>();
        var issueJson = payload["issue"]!.AsObject();
        if (!HandledActions.Contains(action) || issueJson["state"]?.GetValue<string>() == "closed")
        {
            log.WriteLine($"ReportTruth: skipping issue action '{action}'.");
            return 0;
        }

        var config = new ActionConfig
        {
            LabelPrefix = Input("label-prefix") is { Length: > 0 } p ? p : "reporttruth/",
            AddLabels = Input("add-labels") != "false",
            RequireReproLink = Input("require-repro-link") == "true",
            AskOn = Input("ask-on") == "inferred" ? AskPolicy.Inferred : AskPolicy.BlankFields,
            DryRun = Input("dry-run") == "true",
        };
        var labels = (issueJson["labels"] as JsonArray ?? [])
            .Select(l => l?["name"]?.GetValue<string>()).OfType<string>().ToList();
        var repo = payload["repository"]!;
        var issue = new IssueRef(repo["owner"]!["login"]!.GetValue<string>(), repo["name"]!.GetValue<string>(),
            issueJson["number"]!.GetValue<int>(), labels);

        var result = Triage.Run(
            new IssueInput(issueJson["title"]?.GetValue<string>() ?? "", issueJson["body"]?.GetValue<string>(), labels),
            new TriageOptions { LabelPrefix = config.LabelPrefix, RequireReproLink = config.RequireReproLink, AskOn = config.AskOn });
        log.WriteLine($"ReportTruth: {issue.Owner}/{issue.Repo}#{issue.Number} kind={result.Kind} ({result.KindReason}) verdict={result.Verdict}");
        foreach (var f in result.Findings)
            log.WriteLine($"  [{f.Status}{(f.Required ? ", required" : "")}] {f.Title}: {f.Reason}");

        var token = Input("github-token") ?? env("GITHUB_TOKEN");
        IIssueApi? api = string.IsNullOrEmpty(token) ? null
            : (apiFactory ?? (t => GitHubIssueApi.Create(t, env("GITHUB_API_URL") ?? "https://api.github.com")))(token);
        if (api is null && !config.DryRun)
        {
            log.WriteLine("::error::ReportTruth: no GitHub token. Pass `github-token` or give the job `permissions: issues: write`.");
            return 1;
        }

        var comments = api is null ? [] : await api.ListCommentsAsync(issue, ct);
        var actions = Planner.Plan(result, issue, comments, config);
        if (actions.Count == 0) log.WriteLine("ReportTruth: no changes needed.");
        foreach (var a in actions)
        {
            if (config.DryRun)
            {
                log.WriteLine($"[dry-run] {Describe(a)}");
                if (a is CreateComment or UpdateComment) log.WriteLine(a is CreateComment c ? c.Body : ((UpdateComment)a).Body);
                continue;
            }
            switch (a)
            {
                case CreateComment c: await api!.CreateCommentAsync(issue, c.Body, ct); break;
                case UpdateComment u: await api!.UpdateCommentAsync(issue, u.CommentId, u.Body, ct); break;
                case AddLabels l: await api!.AddLabelsAsync(issue, l.Labels, ct); break;
                case RemoveLabel r: await api!.RemoveLabelAsync(issue, r.Label, ct); break;
            }
            log.WriteLine($"ReportTruth: {Describe(a)}");
        }

        if (env("GITHUB_OUTPUT") is { Length: > 0 } output)
            await File.AppendAllTextAsync(output,
                $"verdict={Kebab(result.Verdict.ToString())}\nkind={Kebab(result.Kind.ToString())}\n", ct);
        return 0;
    }

    // GitHub exposes `with:` inputs as INPUT_<NAME> (upper case, hyphens kept).
    private string? Input(string name) =>
        env("INPUT_" + name.ToUpperInvariant()) ?? env("INPUT_" + name.ToUpperInvariant().Replace('-', '_'));

    private static string Describe(PlannedAction a) => a switch
    {
        CreateComment => "create comment",
        UpdateComment u => $"update comment {u.CommentId}",
        AddLabels l => $"add labels {string.Join(", ", l.Labels)}",
        RemoveLabel r => $"remove label {r.Label}",
        _ => a.GetType().Name,
    };

    private static string Kebab(string s) =>
        string.Concat(s.Select((ch, i) => char.IsUpper(ch) && i > 0 ? "-" + char.ToLowerInvariant(ch) : char.ToLowerInvariant(ch).ToString()));
}
