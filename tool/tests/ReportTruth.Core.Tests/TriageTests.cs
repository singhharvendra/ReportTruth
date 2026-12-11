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
        var r = Triage.Run(IssueInput.Of("[Bug] parse fails on commas", body), Inferred);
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
        var r = Triage.Run(IssueInput.Of("Prototype pollution in merge", body), Inferred);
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

    // ------------------------------------------------ v0.2.0: fixes from the held-out evaluation

    private static Finding Find(TriageResult r, string id) => r.Findings.Single(f => f.Id == id);

    [Theory]
    [InlineData("Saving the settings fails with HTTP 500 after the upgrade to 3.1.0.")]
    [InlineData("Since 3.1.0 the export button no longer works for large files.")]
    [InlineData("The counter shows 18 instead of 9 when the list is reloaded in 3.1.0.")]
    [InlineData("In 3.1.0 the dashboard doesn't respect the date range setting at all.")]
    public void A_described_failure_implies_the_expected_behaviour(string body)
    {
        var r = Triage.Run(IssueInput.Of("Settings page problem", body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "expected-actual").Status);
    }

    [Fact]
    public void Expected_still_asked_when_no_failure_is_described()
    {
        var r = Triage.Run(IssueInput.Of("Sidebar width", "Version 3.1.0. The sidebar is 240 pixels wide on the settings page today.", "bug"));
        Assert.Equal(FindingStatus.Missing, Find(r, "expected-actual").Status);
    }

    [Fact]
    public void Bold_and_italic_labels_are_sections()
    {
        const string body = """
            **Version**
            4.3.1

            **Steps to reproduce**
            Open the editor and remove the second model from the page.

            _Expected_: the model disappears.
            _Actual_: the model stays visible.
            """;
        var r = Triage.Run(IssueInput.Of("Removed model stays visible", body, "bug"));
        Assert.Equal(Verdict.Complete, r.Verdict);
    }

    [Fact]
    public void Steps_label_with_colon_and_unnumbered_lines_counts_as_steps()
    {
        const string body = """
            Version 2.0.1. The proxy blocks every request.
            Steps to Reproduce:
            Create a new proxy host. Point it at an internal service. Save it.
            """;
        var r = Triage.Run(IssueInput.Of("Proxy blocks traffic", body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "steps").Status);
    }

    [Theory]
    [InlineData("When I open a project with two windows, the second window is blank.")]
    [InlineData("Run `npm run build -- --watch` and edit any file: the build is not triggered.")]
    public void Steps_in_a_sentence_or_a_command_count(string body)
    {
        var r = Triage.Run(IssueInput.Of("Second window blank", "Version 1.2.0. " + body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "steps").Status);
    }

    [Theory]
    [InlineData("**Emulator version**\n2026_05_30\n\nThe game is stuck on the loading screen.")]
    [InlineData("Build 2025-08-15 of the emulator: the game is stuck on the loading screen.")]
    [InlineData("Reproduced on develop @ 5ab62913: the game is stuck on the loading screen.")]
    [InlineData("Using the latest release; the game is stuck on the loading screen.")]
    [InlineData("Framework version 12: the game is stuck on the loading screen.")]
    public void Dated_builds_commits_and_latest_count_as_a_version(string body)
    {
        var r = Triage.Run(IssueInput.Of("Stuck on loading screen", body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "version").Status);
    }

    [Fact]
    public void A_plain_date_is_still_not_a_version()
    {
        var r = Triage.Run(IssueInput.Of("Stuck on loading screen", "Since 2025.1.2 the game is stuck on the loading screen every time.", "bug"));
        Assert.Equal(FindingStatus.Missing, Find(r, "version").Status);
    }

    [Theory]
    [InlineData("[Docs] Broken link in the README", ReportKind.Documentation)]
    [InlineData("docs: clarify the install section", ReportKind.Documentation)]
    [InlineData("[Chore] Remove a dead feature flag", ReportKind.Task)]
    [InlineData("ci(workflow): nightly job fails", ReportKind.Task)]
    [InlineData("【feature】Move the buttons to the right", ReportKind.Feature)]
    public void Title_prefix_beats_a_template_bug_label(string title, ReportKind kind)
    {
        var r = Triage.Run(IssueInput.Of(title, "Some description long enough not to count as an empty report.", "bug"));
        Assert.Equal(kind, r.Kind);
        Assert.Equal(Verdict.NotApplicable, r.Verdict);
    }

    [Fact]
    public void Security_reports_are_not_asked_for_expected_vs_actual()
    {
        var r = Triage.Run(IssueInput.Of("Signature check bypass", "Version 2.0.0. An attacker can skip the signature check. Proof of concept:\n```\ncurl -d 'x=1' http://localhost/\n```"));
        Assert.Equal(ReportKind.Security, r.Kind);
        Assert.DoesNotContain(r.Findings, f => f.Id == "expected-actual");
    }

    [Fact]
    public void Mostly_non_latin_reports_are_not_judged_on_wording()
    {
        var r = Triage.Run(IssueInput.Of("导出功能", "版本 2.1.0。点击导出按钮以后，页面没有任何反应，也没有生成文件。", "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "expected-actual").Status);
        Assert.Equal(FindingStatus.Present, Find(r, "steps").Status);
    }

    [Fact]
    public void Short_chinese_request_is_not_empty()
    {
        var r = Triage.Run(IssueInput.Of("请求新增风格", "请求加一个红色风格的主题模板，谢谢"));
        Assert.NotEqual(Verdict.Empty, r.Verdict);
    }

    // ------------------------------------------------ v0.3.0: fixes from the round-2 evaluation

    [Theory]
    [InlineData("`startQuery` in `pkg/db/db_client/db_client_execute.go` never closes the rows, so each retry leaks them.")]
    [InlineData("The handler at app/src/main/kotlin/Handler.kt:44 skips the signature check, so events are accepted.")]
    [InlineData("The body is copied twice in core/src/http.ts#L170 for every filter.")]
    public void A_report_pointing_at_source_code_does_not_need_a_version(string body)
    {
        var r = Triage.Run(IssueInput.Of("Rows leak on retry", body, "bug"));
        var v = Find(r, "version");
        Assert.Equal(FindingStatus.Missing, v.Status);
        Assert.False(v.Required);
    }

    [Theory]
    [InlineData("### Commit hash\nbc0608afb88e6a29480d64b00b7b672eeec83e9f\n\nThe audio is distorted.")]
    [InlineData("On master at `a5bb8b9c`, the images are dropped from the message.")]
    [InlineData("### Environment\nLatest\n\nThe editor shifts down when switching tabs.")]
    [InlineData("I am trying out the reload module in http4k v6 and nothing happens.")]
    [InlineData("The [current implementation](https://github.com/acme/w/blob/6.20.0.3/core/http.kt) copies the body.")]
    public void More_version_forms_are_accepted(string body)
    {
        var r = Triage.Run(IssueInput.Of("Problem", body.Replace("\\n", "\n"), "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "version").Status);
    }

    [Theory]
    [InlineData("File c:\\Users\\me\\envs\\geo\\Lib\\site-packages\\geobr\\list_geobr.py:22, in list_geobr() raises ValueError.")]
    [InlineData("Add this view to `app/index.tsx` and the shadow is not applied.")]
    [InlineData("See https://github.com/other/lib/blob/main/src/video.c#L120 for the call that fails.")]
    public void Stack_traces_own_files_and_links_still_need_a_version(string body)
    {
        var r = Triage.Run(IssueInput.Of("Problem", body, "bug"), Inferred);
        Assert.True(Find(r, "version").Required);
    }

    [Fact]
    public void An_ip_address_is_still_not_a_version()
    {
        var r = Triage.Run(IssueInput.Of("Cannot connect", "Connecting to 192.168.1.20 fails with a timeout every time I try it.", "bug"));
        Assert.Equal(FindingStatus.Missing, Find(r, "version").Status);
    }

    [Theory]
    [InlineData("When using pnpm with node-linker=hoisted, shadow classes have no effect.")]
    [InlineData("After uninstalling a plugin the tool asks to remove the existing connections.")]
    [InlineData("I followed the instructions in the README and the install fails on Windows.")]
    [InlineData("I'm trying to cross compile the example app for Windows and the linker fails.")]
    public void Steps_described_as_a_situation_count(string body)
    {
        var r = Triage.Run(IssueInput.Of("Problem", "Version 1.0.0. " + body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "steps").Status);
    }

    [Theory]
    [InlineData("The keyboard disappears by itself while typing in version 2.1.0.")]
    [InlineData("Version 4.1.31 includes a 10 MB test binary by mistake.")]
    public void More_failure_words_imply_the_expected_behaviour(string body)
    {
        var r = Triage.Run(IssueInput.Of("Problem", body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "expected-actual").Status);
    }

    [Fact]
    public void A_portuguese_report_with_english_code_is_not_judged_on_wording()
    {
        const string body = "Olá, estou no R e tenho um MacBook. Baixei a nova versão do pacote e quando tento baixar os dados acontece isso: `read_municipality(year = 2010)` retorna um erro. Gostaria de saber o que preciso fazer para conseguir resolver isso.";
        var r = Triage.Run(IssueInput.Of("Read Municipality não funciona", body, "bug"));
        Assert.Equal(FindingStatus.Present, Find(r, "steps").Status);
        Assert.Equal(FindingStatus.Present, Find(r, "expected-actual").Status);
    }

    // ------------------------------------------------ v0.4.0: ask only on explicit evidence

    private static readonly TriageOptions Inferred = new() { AskOn = AskPolicy.Inferred };

    [Fact]
    public void By_default_an_item_missing_from_free_text_is_not_asked_for()
    {
        var input = IssueInput.Of("bug: crash", "The app crashes every time I click the save button in the editor.");
        var r = Triage.Run(input);
        Assert.Equal(Verdict.Complete, r.Verdict);
        Assert.Null(r.Comment);
        var v = Find(r, "version");
        Assert.Equal(FindingStatus.Missing, v.Status);
        Assert.False(v.Required);
        Assert.Equal(Verdict.NeedsInfo, Triage.Run(input, Inferred).Verdict);
    }

    [Theory]
    [InlineData("### Application version\n\n_No response_")]
    [InlineData("**Version**\nN/A")]
    [InlineData("### Version\n\n<!-- e.g. 1.2.3 -->")]
    public void A_blank_version_field_is_asked_for(string field)
    {
        var body = "### Describe the bug\n\nThe app crashes every time I click the save button in the editor.\n\n" + field.Replace("\\n", "\n");
        var r = Triage.Run(IssueInput.Of("Crash on save", body, "bug"));
        Assert.Equal(Verdict.NeedsInfo, r.Verdict);
        Assert.True(Find(r, "version").Required);
        Assert.Contains("Affected version", r.Comment);
    }

    [Fact]
    public void Empty_numbered_steps_count_as_a_blank_field()
    {
        const string body = """
            ### Describe the bug
            Version 2.4.0. The project file is corrupted afterwards.

            ### Steps to reproduce
            1.
            2.
            3.
            """;
        var r = Triage.Run(IssueInput.Of("Save fails", body, "bug"));
        Assert.True(Find(r, "steps").Required);
        Assert.Equal(Verdict.NeedsInfo, r.Verdict);
    }

    [Fact]
    public void A_field_answered_under_another_matching_heading_is_not_blank()
    {
        const string body = """
            ### Describe the bug
            Saving a large project fails with an error.

            ### Version
            _No response_

            ### Release
            2.4.0
            """;
        var r = Triage.Run(IssueInput.Of("Save fails", body, "bug"));
        Assert.NotEqual(Verdict.NeedsInfo, r.Verdict);
    }

    [Fact]
    public void A_near_empty_report_is_still_asked_for_a_description()
    {
        var r = Triage.Run(IssueInput.Of("It broke", "help"));
        Assert.Equal(Verdict.Empty, r.Verdict);
        Assert.NotNull(r.Comment);
    }

    [Fact]
    public void A_comment_for_a_blank_field_lists_other_possible_gaps_as_optional()
    {
        const string body = """
            ### What happened?
            The app crashes every time I click the save button in the editor.

            ### Version
            _No response_
            """;
        var r = Triage.Run(IssueInput.Of("Crash on save", body, "bug"));
        Assert.Contains("Affected version", r.Comment);
        Assert.Contains("Also helpful", r.Comment);
        Assert.False(Find(r, "steps").Required);
    }
}
