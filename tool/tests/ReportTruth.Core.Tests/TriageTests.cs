using ReportTruth.Core;

namespace ReportTruth.Core.Tests;

// All issue texts here are synthetic. Real report bodies are never stored in the repo (D13).
public class TriageTests
{
    private const string CompleteBug = """
        ### Version
        2.4.1

        ### Steps to reproduce
        1. Install the package
        2. Call `parse("a,b")`

        ### Expected behavior
        Returns two items.

        ### Actual behavior
        It throws.

        ```
        TypeError: cannot read properties of undefined
        ```

        OS: Ubuntu 24.04
        """;

    [Fact]
    public void Complete_bug_report_is_silent()
    {
        var r = Triage.Run(IssueInput.Of("[Bug] parse fails on commas", CompleteBug));
        Assert.Equal(ReportKind.Bug, r.Kind);
        Assert.Equal(Verdict.Complete, r.Verdict);
        Assert.Null(r.Comment);
        Assert.Empty(r.SuggestedLabels);
    }

    [Fact]
    public void Empty_issue_form_is_empty_not_needs_info()
    {
        var body = """
            ### Version

            _No response_

            ### Steps to reproduce

            _No response_

            - [ ] I searched existing issues
            """;
        var r = Triage.Run(IssueInput.Of("help", body));
        Assert.Equal(Verdict.Empty, r.Verdict);
        Assert.Contains("reporttruth/empty", r.SuggestedLabels);
        Assert.StartsWith(Triage.CommentMarker, r.Comment);
    }

    [Fact]
    public void Unfilled_key_value_template_is_empty()
    {
        var body = "Does this issue occur when all extensions are disabled?: Yes/No\n- App Version:\n- OS Version:\n\nSteps to Reproduce:\n\n1.\n2.";
        Assert.Equal(Verdict.Empty, Triage.Run(IssueInput.Of("bug test", body)).Verdict);
    }

    [Fact]
    public void Behavioural_bug_words_classify_as_bug()
    {
        var r = Triage.Run(IssueInput.Of("Editor freezes after import", "Since the last update the editor no longer responds after importing a large file and the import never finishes."));
        Assert.Equal(ReportKind.Bug, r.Kind);
    }

    [Fact]
    public void Crash_reports_imply_expected_behaviour()
    {
        var t = new IssueText("Editor crashes on exit", "Closing the editor with a camera feed open ends in SIGBUS in the camera server on version 4.2.1.");
        Assert.Equal(FindingStatus.Present, Triage.CheckExpectedActual(t).Status);
    }

    [Fact]
    public void Template_comments_do_not_count_as_content()
    {
        var body = "<!-- Please describe the bug in detail, including steps to reproduce and the expected result. -->";
        Assert.Equal(Verdict.Empty, Triage.Run(IssueInput.Of("bug", body)).Verdict);
    }

    [Fact]
    public void Missing_version_is_asked_for_specifically()
    {
        var body = CompleteBug.Replace("### Version\n2.4.1\n", "").Replace("### Version\r\n2.4.1\r\n", "");
        var r = Triage.Run(IssueInput.Of("[Bug] parse fails on commas", body));
        Assert.Equal(Verdict.NeedsInfo, r.Verdict);
        Assert.Equal(["version"], r.Missing.Where(f => f.Required).Select(f => f.Id));
        Assert.Contains("exact version", r.Comment);
        Assert.Contains("reporttruth/needs-info", r.SuggestedLabels);
    }

    [Fact]
    public void Ip_addresses_and_dates_are_not_versions()
    {
        var t = new IssueText("x", "Server at 192.168.1.10 failed on 2026.12.09");
        Assert.Equal(FindingStatus.Missing, Triage.CheckVersion(t).Status);
    }

    [Fact]
    public void Reproduction_link_counts_as_steps()
    {
        var t = new IssueText("x", "Repro: https://github.com/someone/minimal-repro");
        var f = Triage.CheckSteps(t, new TriageOptions());
        Assert.Equal(FindingStatus.Present, f.Status);
        Assert.Contains("github.com/someone/minimal-repro", f.Evidence);
    }

    [Fact]
    public void Required_repro_link_is_enforced_when_configured()
    {
        var t = new IssueText("x", "1. run it\n2. see error");
        Assert.Equal(FindingStatus.Missing, Triage.CheckSteps(t, new TriageOptions { RequireReproLink = true }).Status);
    }

    [Fact]
    public void Feature_requests_are_not_checked()
    {
        var r = Triage.Run(IssueInput.Of("[Feature] add dark mode", "It would be great to have a dark mode for the settings page, matching the OS theme."));
        Assert.Equal(ReportKind.Feature, r.Kind);
        Assert.Equal(Verdict.NotApplicable, r.Verdict);
        Assert.Null(r.Comment);
    }

    [Fact]
    public void Security_claim_without_poc_needs_poc_and_mentions_private_channel()
    {
        var body = "There is a prototype pollution vulnerability in the merge function in version 4.17.21. An attacker can modify Object.prototype, which is expected to be impossible but actually works.";
        var r = Triage.Run(IssueInput.Of("Prototype pollution in merge", body));
        Assert.Equal(ReportKind.Security, r.Kind);
        Assert.Equal(Verdict.NeedsInfo, r.Verdict);
        Assert.Contains(r.Missing, f => f.Id == "poc");
        Assert.Contains("reporttruth/security-claim", r.SuggestedLabels);
        Assert.Contains("SECURITY.md", r.Comment);
    }

    [Fact]
    public void Comment_never_judges_validity_or_authorship()
    {
        var r = Triage.Run(IssueInput.Of("bug: crash", "It crashes."));
        Assert.NotNull(r.Comment);
        foreach (var word in new[] { "invalid", "spam", "slop", "AI-generated", "close this", "closing" })
            Assert.DoesNotContain(word, r.Comment, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("never closes issues", r.Comment);
    }

    [Fact]
    public void Every_finding_explains_itself()
    {
        var r = Triage.Run(IssueInput.Of("[Bug] parse fails on commas", CompleteBug));
        Assert.All(r.Findings, f => Assert.False(string.IsNullOrWhiteSpace(f.Reason)));
    }

    [Theory]
    [InlineData("How do I configure the proxy?", ReportKind.Question)]
    [InlineData("App crashes when saving", ReportKind.Bug)]
    [InlineData("Heap overflow in header parser", ReportKind.Security)]
    public void Classifies_by_title(string title, ReportKind expected) =>
        Assert.Equal(expected, Triage.Run(IssueInput.Of(title, "Some longer description text so the report is not empty at all.")).Kind);

    [Fact]
    public void Labels_take_precedence_over_title()
    {
        var r = Triage.Run(new IssueInput("How do I fix this?", "Some longer description text so the report is not empty at all.", ["bug"]));
        Assert.Equal(ReportKind.Bug, r.Kind);
    }
}
