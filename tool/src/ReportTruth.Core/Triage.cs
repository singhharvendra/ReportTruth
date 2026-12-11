using System.Text.RegularExpressions;

namespace ReportTruth.Core;

/// <summary>When the tool asks the reporter for a missing item.</summary>
public enum AskPolicy
{
    /// <summary>
    /// Ask only when the evidence is explicit: the report is near-empty, or a template field for
    /// the item was left blank ("_No response_", an empty heading). Items that only look missing
    /// from the free text are listed as "may be missing", never asked for on their own.
    /// </summary>
    BlankFields,
    /// <summary>Ask for every required item the rules do not find in the text (v0.1–v0.3 behaviour).</summary>
    Inferred,
}

public sealed record TriageOptions
{
    /// <summary>When to ask for a missing item. See <see cref="AskPolicy"/>.</summary>
    public AskPolicy AskOn { get; init; } = AskPolicy.BlankFields;
    /// <summary>Prefix for labels the tool suggests (e.g. "reporttruth/needs-info").</summary>
    public string LabelPrefix { get; init; } = "reporttruth/";
    /// <summary>Require a link to a runnable reproduction (repo, sandbox) for bug reports.</summary>
    public bool RequireReproLink { get; init; }
    /// <summary>Below this many letters/digits of reporter-written text, a report counts as empty.</summary>
    public int EmptyThreshold { get; init; } = 25;
}

/// <summary>
/// Model-free (v1) triage: classifies the report, checks completeness, and drafts a comment
/// only when something is missing. It never judges whether the claim is true or who wrote it
/// (D10, D18), and never decides to close anything (D11).
/// </summary>
public static partial class Triage
{
    public const string CommentMarker = "<!-- reporttruth:triage -->";

    public static TriageResult Run(IssueInput issue, TriageOptions? options = null)
    {
        options ??= new TriageOptions();
        var t = new IssueText(issue.Title, issue.Body);
        var (kind, kindReason) = Classify(issue, t);
        var findings = new List<Finding>();
        Verdict verdict;

        if (t.SubstantiveLength < options.EmptyThreshold && t.CodeBlocks.Count == 0)
        {
            findings.Add(new("content", "Description", FindingStatus.Missing, true,
                $"Only {t.SubstantiveLength} letters or digits remain after removing template text.",
                AskReporter: "a description of the problem: what you did, what you expected, and what happened instead"));
            verdict = Verdict.Empty;
        }
        else if (kind is ReportKind.Bug or ReportKind.Security)
        {
            findings.Add(CheckVersion(t));
            findings.Add(CheckSteps(t, options));
            // A security report is judged by its proof of concept and impact, not by "expected vs actual".
            if (kind == ReportKind.Bug) findings.Add(CheckExpectedActual(t));
            findings.Add(CheckErrorOutput(t));
            findings.Add(CheckEnvironment(t));
            if (kind == ReportKind.Security)
            {
                findings.Add(CheckProofOfConcept(t));
                findings.Add(CheckImpact(t));
                findings.Add(new("private-channel", "Private reporting", FindingStatus.Info, false,
                    "The report describes a security issue. Undisclosed vulnerabilities belong in the project's private channel (see SECURITY.md), not a public issue."));
            }
            if (options.AskOn == AskPolicy.BlankFields)
                for (var i = 0; i < findings.Count; i++)
                    findings[i] = OnlyIfFieldBlank(findings[i], t);
            verdict = findings.Any(f => f.Required && f.Status == FindingStatus.Missing)
                ? Verdict.NeedsInfo : Verdict.Complete;
        }
        else verdict = Verdict.NotApplicable;

        var labels = new List<string>();
        if (verdict == Verdict.NeedsInfo) labels.Add(options.LabelPrefix + "needs-info");
        if (verdict == Verdict.Empty) labels.Add(options.LabelPrefix + "empty");
        if (kind == ReportKind.Security) labels.Add(options.LabelPrefix + "security-claim");

        var comment = verdict is Verdict.NeedsInfo or Verdict.Empty
            ? CommentRenderer.Render(kind, verdict, findings) : null;
        return new TriageResult(kind, kindReason, verdict, findings, labels, comment);
    }

    // Template headings that ask for each item. A blank one means the reporter saw the question
    // and skipped it, which is the only case the default policy asks about.
    private static readonly Dictionary<string, string[]> FieldHeadings = new()
    {
        ["version"] = ["version", "release", "build", "commit"],
        ["steps"] = ["steps", "reproduc", "repro", "how to"],
        ["expected-actual"] = ["expected", "actual", "what happened", "current behavio", "outcome", "instead"],
        ["poc"] = ["proof of concept", "poc", "reproduc"],
        ["impact"] = ["impact"],
    };

    /// <summary>
    /// Under <see cref="AskPolicy.BlankFields"/>: a required item that is missing stays required
    /// only if its template field was left blank. Otherwise it becomes optional ("may be missing").
    /// </summary>
    private static Finding OnlyIfFieldBlank(Finding f, IssueText t)
    {
        if (!f.Required || f.Status != FindingStatus.Missing) return f;
        if (FieldHeadings.TryGetValue(f.Id, out var keys) && t.BlankField(keys) is { } heading)
            return f with { Reason = f.Reason + $" The template field \"{heading}\" was left blank." };
        return f with { Required = false, Reason = f.Reason + " Not asked: the text may say it in a way the rules do not read, and no template field for it was left blank." };
    }

    // ---------------------------------------------------------------- classification

    internal static (ReportKind, string) Classify(IssueInput issue, IssueText t)
    {
        var labels = issue.Labels.Select(l => l.ToLowerInvariant()).ToList();
        string? Label(params string[] keys) => labels.FirstOrDefault(l => keys.Any(k => l.Contains(k, StringComparison.Ordinal)));

        var all = t.Title + "\n" + t.Clean;
        // An explicit title prefix wins over labels: bug templates often add a "bug" label to everything.
        if (DocsTitle().Match(t.Title) is { Success: true } dt) return (ReportKind.Documentation, $"title prefix '{dt.Value.Trim()}'");
        if (TaskTitle().Match(t.Title) is { Success: true } tt) return (ReportKind.Task, $"title prefix '{tt.Value.Trim()}'");
        if (FeatureTitle().Match(t.Title) is { Success: true } ft0) return (ReportKind.Feature, $"title prefix '{ft0.Value.Trim()}'");
        var sec = SecurityTerms().Match(all);
        if (Label("security", "vulnerab") is { } sl) return (ReportKind.Security, $"label '{sl}'");
        if (sec.Success) return (ReportKind.Security, $"security term '{sec.Value}'");
        if (Label("documentation", "docs") is { } dl) return (ReportKind.Documentation, $"label '{dl}'");
        if (Label("chore", "refactor", "tech debt", "tech-debt", "maintenance", "dependencies", "ci") is { } tl
            && !labels.Any(l => l.Contains("bug", StringComparison.Ordinal))) return (ReportKind.Task, $"label '{tl}'");
        if (Label("bug", "defect", "regression", "crash") is { } bl) return (ReportKind.Bug, $"label '{bl}'");
        if (Label("enhancement", "feature", "proposal") is { } fl) return (ReportKind.Feature, $"label '{fl}'");
        if (Label("question", "support", "help wanted") is { } ql) return (ReportKind.Question, $"label '{ql}'");

        if (BugTitle().Match(t.Title) is { Success: true } bt) return (ReportKind.Bug, $"title prefix '{bt.Value.Trim()}'");
        if (t.Section("steps to reproduce", "reproduction", "to reproduce", "how to reproduce", "bug description", "describe the bug",
                "issue description", "tested versions", "current behavior", "current behaviour", "actual behavior", "actual behaviour") is not null)
            return (ReportKind.Bug, "bug report template sections");
        if (t.Section("feature", "proposed solution", "describe the solution") is not null)
            return (ReportKind.Feature, "feature request template sections");
        if (QuestionTitle().IsMatch(t.Title)) return (ReportKind.Question, "title is a question");
        if (ErrorSignal().Match(all) is { Success: true } e) return (ReportKind.Bug, $"error term '{e.Value}'");
        return (ReportKind.Unknown, "no bug, feature or question signal");
    }

    // ---------------------------------------------------------------- checks

    internal static Finding CheckVersion(IssueText t)
    {
        const string id = "version", title = "Affected version";
        var section = t.Section("version", "environment", "system info", "system information");
        // Inside a version section, a dated build ("2026_05_30") is the version.
        if (section is not null && DateValue().Match(section) is { Success: true } dv)
            return new(id, title, FindingStatus.Present, true, "A dated version or build is stated.", dv.Value);
        if (section is not null && BranchWord().Match(section) is { Success: true } bw)
            return new(id, title, FindingStatus.Present, true, "The reporter says which release or branch they use.", bw.Value.Trim());
        foreach (var source in new[] { section, t.Clean, t.Title })
        {
            if (string.IsNullOrEmpty(source)) continue;
            foreach (Match m in VersionLike().Matches(source))
            {
                // "1.2.3.4" is an address, unless it sits in a release or tag link ("blob/6.20.0.3/").
                if (IPv4().IsMatch(m.Value) && !ReleasePath().IsMatch(source[Math.Max(0, m.Index - 30)..m.Index])) continue;
                // "2025.1.2" is a date unless it is called a version or build.
                if (DateLike().IsMatch(m.Value) && !VersionWord().IsMatch(source[Math.Max(0, m.Index - 30)..m.Index])) continue;
                // "Ubuntu 24.04", "Python 3.12": platform versions, not the affected version.
                if (PlatformPrefix().IsMatch(source[Math.Max(0, m.Index - 24)..m.Index])) continue;
                return new(id, title, FindingStatus.Present, true, "A version number is stated.", Snip(source, m));
            }
            if (CommitRef().Match(source) is { Success: true } c)
                return new(id, title, FindingStatus.Present, true, "A commit is referenced.", Snip(source, c));
            if (DateVersion().Match(source) is { Success: true } d)
                return new(id, title, FindingStatus.Present, true, "A dated version or build is stated.", Snip(source, d));
            if (WholeVersion().Match(source) is { Success: true } w)
                return new(id, title, FindingStatus.Present, true, "A version number is stated.", Snip(source, w));
            if (LatestStated().Match(source) is { Success: true } l)
                return new(id, title, FindingStatus.Present, true, "The reporter says which release or branch they use.", Snip(source, l));
            if (MajorVersion().Match(source) is { Success: true } mv)
                return new(id, title, FindingStatus.Present, true, "A major version is stated.", Snip(source, mv));
        }
        // A report that points at a source file or line refers to the current code: a release
        // number adds little, so the version becomes optional instead of being asked for.
        if (SourceRefs(t.Clean).FirstOrDefault() is { } src)
            return new(id, title, FindingStatus.Missing, false,
                "No version, but the report points at the source code, so it refers to the current code (version not required).", src);
        return new(id, title, FindingStatus.Missing, true,
            section is not null ? "The version section is empty or contains no version number." : "No version number or commit found.",
            AskReporter: "the exact version you are using (and whether it still happens on the latest release)");
    }

    internal static Finding CheckSteps(IssueText t, TriageOptions o)
    {
        const string id = "steps", title = "Steps to reproduce";
        var link = ReproLink().Match(t.Clean);
        if (o.RequireReproLink && !link.Success)
            return new(id, title, FindingStatus.Missing, true, "This project asks for a link to a runnable reproduction; none found.",
                AskReporter: "a link to a minimal runnable reproduction (a repository or online sandbox)");
        if (link.Success)
            return new(id, title, FindingStatus.Present, true, "A reproduction link is provided.", link.Value);

        var section = t.Section("steps to reproduce", "reproduction", "to reproduce", "how to reproduce", "steps", "repro");
        if (section is { Length: >= 15 })
            return new(id, title, FindingStatus.Present, true, "A reproduction section is filled in.", First(section));
        var numbered = NumberedStep().Matches(t.Clean);
        if (numbered.Count >= 2)
            return new(id, title, FindingStatus.Present, true, $"{numbered.Count} numbered steps.", numbered[0].Value.Trim());
        var code = t.CodeBlocks.FirstOrDefault(c => c.Length > 0 && !StackTrace().IsMatch(c));
        if (code is not null)
            return new(id, title, FindingStatus.Present, true, "A code sample or command is included.", First(code));
        if (InlineCommand().Match(t.Clean) is { Success: true } cmd)
            return new(id, title, FindingStatus.Present, true, "A command to run is given.", cmd.Value);
        var prose = ProseSteps().Match(t.Prose);
        if (!prose.Success) prose = GerundSteps().Match(t.Prose);
        if (prose.Success)
            return new(id, title, FindingStatus.Present, true, "The steps are described in the text.", First(prose.Value));
        if (!t.LooksEnglish)
            return new(id, title, FindingStatus.Present, true, "Not checked: the report is not written in English, and these rules read English wording.");
        return new(id, title, FindingStatus.Missing, true,
            section is not null ? "The reproduction section is empty or too short to follow." : "No steps, code sample or reproduction link found.",
            AskReporter: "minimal steps or a code sample that reproduces the problem");
    }

    internal static Finding CheckExpectedActual(IssueText t)
    {
        const string id = "expected-actual", title = "Expected vs actual behaviour";
        var expSection = t.Section("expected");
        var actSection = t.Section("actual", "what happens", "what happened", "what is actually happening", "current behavior", "current behaviour",
            "what did you see", "observed", "what's wrong", "what is wrong", "problem", "describe the bug", "bug description", "summary", "description");
        var exp = expSection is { Length: > 0 } || ExpectedPhrase().IsMatch(t.Prose);
        var act = actSection is { Length: > 0 } || ActualPhrase().IsMatch(t.Prose) || t.CodeBlocks.Any(c => StackTrace().IsMatch(c));
        if (exp && act)
            return new(id, title, FindingStatus.Present, true, "Both the expected and the actual behaviour are described.");
        // A crash, hang or memory error implies the expected behaviour ("it should not crash").
        if (CrashLike().Match(t.Title + "\n" + t.Clean) is { Success: true } crash)
            return new(id, title, FindingStatus.Present, true,
                "The actual behaviour is a crash, hang or memory error, so the expected behaviour is implied.", crash.Value);
        // A described failure implies the expected behaviour ("it should not fail").
        if (Failure().Match(t.Title + "\n" + t.Prose) is { Success: true } fail)
            return new(id, title, FindingStatus.Present, true,
                "The report describes a failure, so the expected behaviour is implied.", fail.Value);
        if (t.CodeBlocks.Any(c => StackTrace().IsMatch(c)) || StackTrace().IsMatch(t.Clean))
            return new(id, title, FindingStatus.Present, true, "Error output shows what happened; the expected behaviour is implied.");
        if (!t.LooksEnglish)
            return new(id, title, FindingStatus.Present, true, "Not checked: the report is not written in English, and these rules read English wording.");
        var missing = (exp, act) switch
        {
            (false, false) => "what you expected to happen and what happened instead",
            (false, true) => "what you expected to happen instead",
            _ => "what actually happened (the error, output or wrong result)",
        };
        return new(id, title, FindingStatus.Missing, true,
            $"Missing: {(exp ? "actual" : act ? "expected" : "expected and actual")} behaviour.", AskReporter: missing);
    }

    internal static Finding CheckErrorOutput(IssueText t)
    {
        var trace = t.CodeBlocks.Select(c => StackTrace().Match(c)).FirstOrDefault(m => m.Success)
                    ?? StackTrace().Match(t.Clean);
        if (trace.Success)
            return new("error-output", "Error output or logs", FindingStatus.Present, false, "Error output is included.", trace.Value.Trim());
        return new("error-output", "Error output or logs", FindingStatus.Missing, false,
            "No error message, stack trace or log output found (recommended, not required).",
            AskReporter: "the full error message or log output, if there is one");
    }

    internal static Finding CheckEnvironment(IssueText t)
    {
        var m = OsName().Match(t.Clean);
        return m.Success
            ? new("environment", "Environment", FindingStatus.Present, false, "The operating system or platform is stated.", m.Value)
            : new("environment", "Environment", FindingStatus.Missing, false, "No operating system or platform found (recommended).",
                AskReporter: "your operating system and runtime (for example Node, Python or browser version)");
    }

    internal static Finding CheckProofOfConcept(IssueText t)
    {
        var section = t.Section("proof of concept", "poc", "exploit", "reproduction", "steps");
        if (section is { Length: >= 15 } || t.CodeBlocks.Count > 0 || ReproLink().IsMatch(t.Clean))
            return new("poc", "Proof of concept", FindingStatus.Present, true, "A proof of concept or reproduction is included.");
        return new("poc", "Proof of concept", FindingStatus.Missing, true,
            "A security claim without a runnable proof of concept cannot be verified.",
            AskReporter: "a minimal proof of concept that shows the issue against an unmodified release");
    }

    internal static Finding CheckImpact(IssueText t)
    {
        var section = t.Section("impact");
        if (section is { Length: > 0 } || ImpactPhrase().IsMatch(t.Prose))
            return new("impact", "Impact", FindingStatus.Present, false, "The impact on users is described.");
        return new("impact", "Impact", FindingStatus.Missing, false, "No description of what an attacker could achieve (recommended).",
            AskReporter: "what an attacker could realistically achieve, and under which configuration");
    }

    // ---------------------------------------------------------------- helpers

    private static string Snip(string source, Match m)
    {
        var line = source[..m.Index].LastIndexOf('\n') + 1;
        var end = source.IndexOf('\n', m.Index);
        var text = source[line..(end < 0 ? source.Length : end)].Trim();
        return text.Length <= 80 ? text : text[..77] + "...";
    }

    private static string First(string s)
    {
        var line = s.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        return line.Length <= 80 ? line : line[..77] + "...";
    }

    [GeneratedRegex(@"\b(vulnerabilit(y|ies)|CVE-\d{4}-\d+|remote code execution|\bRCE\b|(heap|stack|buffer) overflow|use[- ]after[- ]free|double free|out[- ]of[- ]bounds (read|write)|\bXSS\b|cross[- ]site scripting|SQL injection|prototype pollution|path traversal|directory traversal|\bSSRF\b|privilege escalation|arbitrary code execution|command injection|denial of service|an attacker (can|could|may)|(authentication|auth|signature|verification) bypass|bypass(es)? (the )?(authentication|signature|verification))", RegexOptions.IgnoreCase)]
    private static partial Regex SecurityTerms();
    [GeneratedRegex(@"^\s*(\[(bug|bug report|regression)\]|(bug|fix|regression)\s*[:\-])", RegexOptions.IgnoreCase)]
    private static partial Regex BugTitle();
    [GeneratedRegex(@"^\s*(\[(feature|feature request|request|enhancement|proposal|rfc)\]|【\s*(feature|feature request|request|enhancement|功能|需求|建议)[^】]*】|(feat|feature|feature request|request|proposal|rfc|enhancement)(\([^)]*\))?\s*[:\-(])", RegexOptions.IgnoreCase)]
    private static partial Regex FeatureTitle();
    [GeneratedRegex(@"^\s*(\[(docs?|documentation|typo)\]|(docs?|documentation)(\([^)]*\))?\s*[:\-])", RegexOptions.IgnoreCase)]
    private static partial Regex DocsTitle();
    [GeneratedRegex(@"^\s*(\[(chore|refactor|ci|test|tests|build|deps|cleanup|maintenance)\]|(chore|refactor|ci|test|tests|build|deps|perf|style)(\([^)]*\))?!?\s*:)", RegexOptions.IgnoreCase)]
    private static partial Regex TaskTitle();
    [GeneratedRegex(@"(^\s*(how (do|can|to)|is it possible|can i|why does|what is)\b)|\?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex QuestionTitle();
    [GeneratedRegex(@"\b(error|exception|crash(es|ed)?|traceback|panic|segfault|segmentation fault|fails?|failed|broken|doesn'?t work|not working|bug|regression|deadlock|hangs?|freezes?|leaks?|incorrect(ly)?|wrong|unexpected(ly)?|no longer|does not|doesn'?t|loses?|corrupt(s|ed)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ErrorSignal();
    [GeneratedRegex(@"\b(crash(es|ed|ing)?|segfault|segmentation fault|SIGSEGV|SIGBUS|SIGABRT|deadlocks?|hangs?|freezes?|panic|use[- ]after[- ]free|double free|heap[- ]buffer[- ]overflow|out[- ]of[- ]bounds|null (pointer|dereference)|memory leak|infinite loop|AddressSanitizer)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CrashLike();
    [GeneratedRegex(@"(?<![\w.])v?\d+\.\d+(\.\d+){0,2}([-+.][0-9A-Za-z.]+)?(?![\w])")]
    private static partial Regex VersionLike();
    [GeneratedRegex(@"^v?\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$")]
    private static partial Regex IPv4();
    [GeneratedRegex(@"\b(ubuntu|debian|fedora|centos|rhel|alpine|windows|win|macos|mac os|os x|ios|android|kernel|python|py|node(\.js)?|nodejs|npm|pnpm|yarn|go|golang|java|jdk|chrome|chromium|firefox|safari|edge|gcc|clang|msvc|cuda|glibc)\s*[:=]?\s*v?$", RegexOptions.IgnoreCase)]
    private static partial Regex PlatformPrefix();
    [GeneratedRegex(@"^(19|20)\d\d\.\d\d?\.\d\d?$")]
    private static partial Regex DateLike();
    [GeneratedRegex(@"(\b(commit( hash| id)?|sha|revision|rev|checkout|build|at|on)\W{0,3}|@\s*|\b(main|master|develop|dev|trunk|head)\s*(@|at)?\W{0,3})(?=[0-9a-f]*\d)[0-9a-f]{7,40}\b", RegexOptions.IgnoreCase)]
    private static partial Regex CommitRef();
    [GeneratedRegex(@"\b(version|release|build|nightly|v)\b\W{0,6}$", RegexOptions.IgnoreCase)]
    private static partial Regex VersionWord();
    [GeneratedRegex(@"\b(version|release|build|nightly|emulator|firmware)\b[^\n]{0,30}?\b(19|20)\d\d[-_.]\d\d?[-_.]\d\d?\b", RegexOptions.IgnoreCase)]
    private static partial Regex DateVersion();
    [GeneratedRegex(@"\b(19|20)\d\d[-_.]\d\d?[-_.]\d\d?\b")]
    private static partial Regex DateValue();
    [GeneratedRegex(@"\bversion\W{0,4}v?\d+\b", RegexOptions.IgnoreCase)]
    private static partial Regex WholeVersion();
    [GeneratedRegex(@"\b(latest (version|release|build|commit|nightly|master|main)|(on|using|from) (the )?(main|master|develop|trunk) branch|nightly build|built from (source|main|master)|version\W{0,4}(main|master|latest|nightly|head))\b", RegexOptions.IgnoreCase)]
    private static partial Regex LatestStated();
    [GeneratedRegex(@"^\W*(latest|main|master|nightly|head|trunk|develop)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BranchWord();
    [GeneratedRegex(@"(blob|tree|tag|tags|releases|download)/v?$|version\W{0,4}$", RegexOptions.IgnoreCase)]
    private static partial Regex ReleasePath();
    [GeneratedRegex(@"(?<![/\w.])v\d{1,3}(?![\w/.])")]
    private static partial Regex MajorVersion();
    // "src/db/client.go:42", "client.go#L42", "`pkg/db/client/execute.go`" (two folders deep, so a
    // reporter's own "app/index.tsx" does not count). Links are left out: the rules do not know
    // which repository the issue belongs to. Lines of a stack trace are skipped.
    [GeneratedRegex(@"[\w./-]+\.(go|rs|py|ts|tsx|js|jsx|mjs|java|kt|cs|cpp|cc|c|h|hpp|rb|php|swift|scala|ex|exs|zig|lua|dart|vue|svelte|sh|cls|sql)(:\d+|#L\d+)\b|`[\w.-]+/[\w.-]+/[\w./-]+\.(go|rs|py|ts|tsx|js|jsx|mjs|java|kt|cs|cpp|cc|c|h|hpp|rb|php|swift|scala|ex|exs|zig|lua|dart|vue|svelte|sh|cls|sql|json|ya?ml|toml)`", RegexOptions.IgnoreCase)]
    private static partial Regex SourceRef();
    [GeneratedRegex(@"Traceback|\bFile ""|\bFile [~/\\A-Za-z]|:\d+, in |site-packages|node_modules|^\s*at |-+>|\bpanic:|goroutine \d+", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex TraceLine();

    private static IEnumerable<string> SourceRefs(string text)
    {
        foreach (Match m in SourceRef().Matches(text))
        {
            var start = text.LastIndexOf('\n', Math.Max(0, m.Index - 1)) + 1;
            var end = text.IndexOf('\n', m.Index);
            var line = text[start..(end < 0 ? text.Length : end)];
            var token = text[(text.LastIndexOfAny([' ', '\n', '(', '<'], Math.Max(0, m.Index - 1)) + 1)..(m.Index + m.Length)];
            if (token.Contains("://")) continue; // part of a link
            if (!TraceLine().IsMatch(line)) yield return m.Value.Trim('`');
        }
    }
    [GeneratedRegex(@"(^|[.!?:]\s+|\n)(when|while|after|on|upon|before)?\s*(using|running|calling|opening|building|installing|creating|connecting|switching|clicking|uploading|downloading|importing|exporting|launching|starting|compiling|configuring|deploying|loading|saving|sending|selecting|enabling|disabling|upgrading|updating|uninstalling|removing|adding)\b[^.\n]{8,}|\b(following|followed) the (instructions|steps|readme|docs|documentation|guide|example|tutorial|quick ?start)\b|\b(i('m| am)?|we('re| are)?) (trying|tried) to \w+[^.\n]{6,}", RegexOptions.IgnoreCase)]
    private static partial Regex GerundSteps();
    [GeneratedRegex(@"`\s*(\$ )?(curl|wget|npm|npx|yarn|pnpm|pip3?|python3?|node|deno|bun|go (run|test|build)|cargo|docker|podman|kubectl|helm|git|make|cmake|dotnet|java|mvn|gradle|nix|bash|sh|uvicorn|poetry|php|composer|ruby|bundle|rails)\b[^`]{2,}`", RegexOptions.IgnoreCase)]
    private static partial Regex InlineCommand();
    [GeneratedRegex(@"\b(when(ever)?|after|once|if) (i|you|we|the user|a user|users)\b[^.\n]{8,}|\bi (ran|run|tried|clicked|opened|called|used|configured|set up|created|installed|launched|started|updated|upgraded|enabled|disabled)\b[^.\n]{8,}", RegexOptions.IgnoreCase)]
    private static partial Regex ProseSteps();
    [GeneratedRegex(@"\b(fails?|failed|failing|failure|doesn'?t work|does not work|didn'?t work|not working|no longer|stopped working|broken|breaks|instead of|rather than|incorrect(ly)?|wrong(ly)?|unexpected(ly)?|not (shown|showing|displayed|found|loaded|loading|rendered|saved|sent|received|triggered|applied|updated|respected|honou?red|supported|recogni[sz]ed|visible|readable)|ignored|ignores|stuck|lost|dropped|drops|leak(s|ing)?|data race|regression|errors?|exceptions?|false positive|cannot|can'?t|unable to|won'?t|doesn'?t|does not|didn'?t|did not|missing|mismatch|bypass(es|ed)?|timed? ?out|times out|denied|refused|rejected|undefined|null|disappear(s|ed|ing)?|vanish(es|ed)?|by mistake|mistakenly|accidentally|shouldn'?t|should not|blank|freez(es|ing)|flicker(s|ing)?|distorted|garbled|misleading|duplicated?|twice|slow|takes (too )?long|corrupt(s|ed)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Failure();
    [GeneratedRegex(@"https?://(github\.com/[\w.-]+/[\w.-]+|gitlab\.com/[\w./-]+|(www\.)?(stackblitz\.com|codesandbox\.io|jsfiddle\.net|codepen\.io|replit\.com|godbolt\.org|play\.vuejs\.org|play\.golang\.org|go\.dev/play|play\.rust-lang\.org|colab\.research\.google\.com)/\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex ReproLink();
    [GeneratedRegex(@"^\s*\d+[.)]\s+\S.*$", RegexOptions.Multiline)]
    private static partial Regex NumberedStep();
    [GeneratedRegex(@"\b(expected|expect|should (be|return|work|not)|supposed to)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ExpectedPhrase();
    [GeneratedRegex(@"\b(actual(ly)?|instead|but (it|i|we|got|get|the)|returns?|throws?|error|exception|crash(es|ed)?|fails?|failed|panic|hangs?|outputs?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ActualPhrase();
    [GeneratedRegex(@"(Traceback \(most recent call last\)|^\s*at [\w$.<>]+ ?\(.*\)|\w*(Error|Exception)(: | \[)|panic: |Segmentation fault|AddressSanitizer|FATAL|^\s*error(\[\w+\])?: )", RegexOptions.Multiline)]
    private static partial Regex StackTrace();
    [GeneratedRegex(@"\b(windows( \d+| 1[01])?|macos( \d+)?|mac os|os x|linux|ubuntu|debian|fedora|arch linux|alpine|android|ios \d+|wsl2?|freebsd|chrome \d+|firefox \d+|safari \d+|node(\.js)? v?\d+|python \d\.\d+|go\s?1\.\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OsName();
    [GeneratedRegex(@"\b(an attacker (can|could|may)|allows? (an )?(attacker|remote)|impact|leads? to|results? in (arbitrary|code|memory))\b", RegexOptions.IgnoreCase)]
    private static partial Regex ImpactPhrase();
}
