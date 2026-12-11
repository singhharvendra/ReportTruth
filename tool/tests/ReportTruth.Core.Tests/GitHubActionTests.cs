using System.Text.Json;
using ReportTruth.Core;
using ReportTruth.GitHub;

namespace ReportTruth.Core.Tests;

public class PlannerTests
{
    private static readonly IssueRef Issue = new("o", "r", 7, []);
    private static readonly ActionConfig Config = new();

    private static TriageResult NeedsInfo() => Triage.Run(IssueInput.Of("bug: crash", "The app crashes every time I click the save button in the editor."), Inferred);
    private static readonly TriageOptions Inferred = new() { AskOn = AskPolicy.Inferred };
    private static TriageResult Complete() => Triage.Run(IssueInput.Of("[Bug] x", """
        ### Version
        1.2.3
        ### Steps to reproduce
        1. open
        2. click save
        ### Expected
        saves
        ### Actual
        throws TypeError: x is undefined
        """));

    [Fact]
    public void Creates_one_comment_and_label_when_info_is_missing()
    {
        var actions = Planner.Plan(NeedsInfo(), Issue, [], Config);
        Assert.Single(actions.OfType<CreateComment>());
        Assert.Equal(["reporttruth/needs-info"], actions.OfType<AddLabels>().Single().Labels);
    }

    [Fact]
    public void Updates_own_comment_in_place_instead_of_posting_again()
    {
        var result = NeedsInfo();
        var old = new IssueComment(42, Triage.CommentMarker + "\nolder text", IsOwn: true);
        var actions = Planner.Plan(result, Issue, [old], Config);
        Assert.Empty(actions.OfType<CreateComment>());
        Assert.Equal(42, actions.OfType<UpdateComment>().Single().CommentId);
    }

    [Fact]
    public void Does_nothing_when_own_comment_is_already_current()
    {
        var result = NeedsInfo();
        var same = new IssueComment(42, result.Comment!, IsOwn: true);
        var issue = Issue with { Labels = ["reporttruth/needs-info"] };
        Assert.Empty(Planner.Plan(result, issue, [same], Config));
    }

    [Fact]
    public void Ignores_marker_in_comments_not_written_by_a_bot()
    {
        var spoof = new IssueComment(1, Triage.CommentMarker + "\nhello", IsOwn: false);
        var actions = Planner.Plan(NeedsInfo(), Issue, [spoof], Config);
        Assert.Single(actions.OfType<CreateComment>());
        Assert.Empty(actions.OfType<UpdateComment>());
    }

    [Fact]
    public void Complete_report_stays_silent_without_earlier_comment()
    {
        Assert.Empty(Planner.Plan(Complete(), Issue, [], Config));
    }

    [Fact]
    public void Complete_after_edit_resolves_own_comment_and_removes_own_label()
    {
        var issue = Issue with { Labels = ["reporttruth/needs-info", "bug"] };
        var old = new IssueComment(42, Triage.CommentMarker + "\ncould you add...", IsOwn: true);
        var actions = Planner.Plan(Complete(), issue, [old], Config);
        Assert.Equal(Planner.ResolvedNote, actions.OfType<UpdateComment>().Single().Body);
        Assert.Equal("reporttruth/needs-info", actions.OfType<RemoveLabel>().Single().Label);
    }

    [Fact]
    public void Never_touches_labels_without_the_prefix()
    {
        var issue = Issue with { Labels = ["bug", "needs-info", "triage"] };
        var actions = Planner.Plan(Complete(), issue, [], Config);
        Assert.Empty(actions.OfType<RemoveLabel>());
    }

    [Fact]
    public void Labels_can_be_turned_off()
    {
        var actions = Planner.Plan(NeedsInfo(), Issue, [], Config with { AddLabels = false });
        Assert.Empty(actions.OfType<AddLabels>());
    }

    [Fact]
    public void Action_types_cannot_close_or_delete()
    {
        // Safety contract: the set of possible actions is closed and contains no close/lock/delete.
        var types = typeof(PlannedAction).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(PlannedAction))).Select(t => t.Name).Order();
        Assert.Equal(["AddLabels", "CreateComment", "RemoveLabel", "UpdateComment"], types);
        var api = typeof(IIssueApi).GetMethods().Select(m => m.Name).Order();
        Assert.Equal(["AddLabelsAsync", "CreateCommentAsync", "ListCommentsAsync", "RemoveLabelAsync", "UpdateCommentAsync"], api);
    }
}

public class ActionRunnerTests
{
    private sealed class FakeApi : IIssueApi
    {
        public List<string> Calls { get; } = [];
        public List<IssueComment> Existing { get; } = [];
        public Task<IReadOnlyList<IssueComment>> ListCommentsAsync(IssueRef i, CancellationToken ct = default) { Calls.Add("list"); return Task.FromResult<IReadOnlyList<IssueComment>>(Existing); }
        public Task CreateCommentAsync(IssueRef i, string body, CancellationToken ct = default) { Calls.Add("create"); return Task.CompletedTask; }
        public Task UpdateCommentAsync(IssueRef i, long id, string body, CancellationToken ct = default) { Calls.Add($"update {id}"); return Task.CompletedTask; }
        public Task AddLabelsAsync(IssueRef i, IReadOnlyList<string> l, CancellationToken ct = default) { Calls.Add("label " + string.Join(",", l)); return Task.CompletedTask; }
        public Task RemoveLabelAsync(IssueRef i, string l, CancellationToken ct = default) { Calls.Add("unlabel " + l); return Task.CompletedTask; }
    }

    private static string WriteEvent(string action, string title, string body, string state = "open")
    {
        var path = Path.Combine(Path.GetTempPath(), $"rp-event-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            action,
            issue = new { number = 5, title, body, state, labels = Array.Empty<object>() },
            repository = new { name = "demo", owner = new { login = "acme" } },
        }));
        return path;
    }

    private static async Task<(int Code, FakeApi Api, string Log)> Run(string eventPath, Dictionary<string, string?>? extra = null)
    {
        var vars = new Dictionary<string, string?> { ["GITHUB_EVENT_NAME"] = "issues", ["GITHUB_EVENT_PATH"] = eventPath, ["INPUT_GITHUB-TOKEN"] = "t", ["INPUT_ASK-ON"] = "inferred" };
        foreach (var (k, v) in extra ?? []) vars[k] = v;
        var api = new FakeApi();
        var log = new StringWriter();
        var code = await new ActionRunner(k => vars.GetValueOrDefault(k), log, _ => api).RunAsync(TestContext.Current.CancellationToken);
        return (code, api, log.ToString());
    }

    [Fact]
    public async Task Opened_incomplete_issue_gets_comment_and_label()
    {
        var (code, api, _) = await Run(WriteEvent("opened", "bug: crash", "The app crashes every time I click the save button in the editor."));
        Assert.Equal(0, code);
        Assert.Equal(["list", "create", "label reporttruth/needs-info"], api.Calls);
    }

    [Fact]
    public async Task Dry_run_never_writes()
    {
        var (code, api, log) = await Run(WriteEvent("opened", "bug: crash", "The app crashes every time I click the save button in the editor."), new() { ["INPUT_DRY-RUN"] = "true" });
        Assert.Equal(0, code);
        Assert.Equal(["list"], api.Calls);
        Assert.Contains("[dry-run] create comment", log);
    }

    [Theory]
    [InlineData("closed", "open")]
    [InlineData("labeled", "open")]
    [InlineData("edited", "closed")]
    public async Task Skips_other_actions_and_closed_issues(string action, string state)
    {
        var (code, api, _) = await Run(WriteEvent(action, "bug: crash", "It crashes.", state));
        Assert.Equal(0, code);
        Assert.Empty(api.Calls);
    }

    [Fact]
    public async Task Writes_outputs()
    {
        var output = Path.GetTempFileName();
        await Run(WriteEvent("opened", "bug: crash", "The app crashes every time I click the save button in the editor."), new() { ["GITHUB_OUTPUT"] = output });
        var text = await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken);
        Assert.Contains("verdict=needs-info", text);
        Assert.Contains("kind=bug", text);
    }
}
