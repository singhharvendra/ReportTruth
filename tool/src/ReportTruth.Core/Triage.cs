using System.Text.RegularExpressions;

namespace ReportTruth.Core;

public sealed record TriageOptions
{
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
            findings.Add(CheckExpectedActual(t));
            findings.Add(CheckErrorOutput(t));
            findings.Add(CheckEnvironment(t));
            if (kind == ReportKind.Security)
            {
                findings.Add(CheckProofOfConcept(t));
                findings.Add(CheckImpact(t));
                findings.Add(new("private-channel", "Private reporting", FindingStatus.Info, false,
                    "The report describes a security issue. Undisclosed vulnerabilities belong in the project's private channel (see SECURITY.md), not a public issue."));
            }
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

    // ---------------------------------------------------------------- classification

    internal static (ReportKind, string) Classify(IssueInput issue, IssueText t)
    {
        var labels = issue.Labels.Select(l => l.ToLowerInvariant()).ToList();
        string? Label(params string[] keys) => labels.FirstOrDefault(l => keys.Any(k => l.Contains(k, StringComparison.Ordinal)));

        var all = t.Title + "\n" + t.Clean;
        var sec = SecurityTerms().Match(all);
        if (Label("security", "vulnerab") is { } sl) return (ReportKind.Security, $"label '{sl}'");
        if (sec.Success) return (ReportKind.Security, $"security term '{sec.Value}'");
        if (Label("bug", "defect", "regression", "crash") is { } bl) return (ReportKind.Bug, $"label '{bl}'");
        if (Label("enhancement", "feature", "proposal") is { } fl) return (ReportKind.Feature, $"label '{fl}'");
        if (Label("question", "support", "help wanted") is { } ql) return (ReportKind.Question, $"label '{ql}'");

        if (BugTitle().Match(t.Title) is { Success: true } bt) return (ReportKind.Bug, $"title prefix '{bt.Value.Trim()}'");
        if (FeatureTitle().Match(t.Title) is { Success: true } ft) return (ReportKind.Feature, $"title prefix '{ft.Value.Trim()}'");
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
        foreach (var source in new[] { section, t.Clean, t.Title })
        {
            if (string.IsNullOrEmpty(source)) continue;
            foreach (Match m in VersionLike().Matches(source))
            {
                if (IPv4().IsMatch(m.Value) || DateLike().IsMatch(m.Value)) continue;
                // "Ubuntu 24.04", "Python 3.12": platform versions, not the affected version.
                if (PlatformPrefix().IsMatch(source[Math.Max(0, m.Index - 24)..m.Index])) continue;
                return new(id, title, FindingStatus.Present, true, "A version number is stated.", Snip(source, m));
            }
            if (CommitRef().Match(source) is { Success: true } c)
                return new(id, title, FindingStatus.Present, true, "A commit is referenced.", Snip(source, c));
        }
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
        var code = t.CodeBlocks.FirstOrDefault(c => c.Split('\n').Length >= 2 && !StackTrace().IsMatch(c));
        if (code is not null)
            return new(id, title, FindingStatus.Present, true, "A code sample is included.", First(code));
        return new(id, title, FindingStatus.Missing, true,
            section is not null ? "The reproduction section is empty or too short to follow." : "No steps, code sample or reproduction link found.",
            AskReporter: "minimal steps or a code sample that reproduces the problem");
    }

    internal static Finding CheckExpectedActual(IssueText t)
    {
        const string id = "expected-actual", title = "Expected vs actual behaviour";
        var expSection = t.Section("expected");
        var actSection = t.Section("actual", "what happens", "what is actually happening", "current behavior", "current behaviour", "what did you see");
        var exp = expSection is { Length: > 0 } || ExpectedPhrase().IsMatch(t.Prose);
        var act = actSection is { Length: > 0 } || ActualPhrase().IsMatch(t.Prose) || t.CodeBlocks.Any(c => StackTrace().IsMatch(c));
        if (exp && act)
            return new(id, title, FindingStatus.Present, true, "Both the expected and the actual behaviour are described.");
        // A crash, hang or memory error implies the expected behaviour ("it should not crash").
        if (CrashLike().Match(t.Title + "\n" + t.Clean) is { Success: true } crash)
            return new(id, title, FindingStatus.Present, true,
                "The actual behaviour is a crash, hang or memory error, so the expected behaviour is implied.", crash.Value);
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

    [GeneratedRegex(@"\b(vulnerabilit(y|ies)|CVE-\d{4}-\d+|remote code execution|\bRCE\b|(heap|stack|buffer) overflow|use[- ]after[- ]free|double free|out[- ]of[- ]bounds (read|write)|\bXSS\b|cross[- ]site scripting|SQL injection|prototype pollution|path traversal|directory traversal|\bSSRF\b|privilege escalation|arbitrary code execution|command injection|denial of service)", RegexOptions.IgnoreCase)]
    private static partial Regex SecurityTerms();
    [GeneratedRegex(@"^\s*(\[(bug|bug report|regression)\]|(bug|fix|regression)\s*[:\-])", RegexOptions.IgnoreCase)]
    private static partial Regex BugTitle();
    [GeneratedRegex(@"^\s*(\[(feature|feature request|request|enhancement|proposal|rfc)\]|(feat|feature|feature request|request|proposal|rfc)\s*[:\-(])", RegexOptions.IgnoreCase)]
    private static partial Regex FeatureTitle();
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
    [GeneratedRegex(@"\b(commit|sha|revision|rev|main@|master@)\W{0,3}[0-9a-f]{7,40}\b", RegexOptions.IgnoreCase)]
    private static partial Regex CommitRef();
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
