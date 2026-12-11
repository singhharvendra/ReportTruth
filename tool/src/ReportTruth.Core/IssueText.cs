using System.Text.RegularExpressions;

namespace ReportTruth.Core;

/// <summary>
/// Issue text with template noise removed and markdown sections indexed.
/// Handles GitHub issue forms ("### Heading" + "_No response_") and classic templates
/// (HTML comments as instructions, unticked checklists).
/// </summary>
public sealed partial class IssueText
{
    public string Title { get; }
    /// <summary>Body without HTML comments and "no response" placeholders.</summary>
    public string Clean { get; }
    /// <summary>Clean body with headings and checklist lines removed: what the reporter wrote.</summary>
    public string Prose { get; }
    /// <summary>Markdown sections: heading (lower-case) → content (trimmed, may be empty).</summary>
    public IReadOnlyList<(string Heading, string Content)> Sections { get; }
    /// <summary>Fenced code blocks.</summary>
    public IReadOnlyList<string> CodeBlocks { get; }

    public IssueText(string title, string? body)
    {
        Title = title.Trim();
        var text = (body ?? "").Replace("\r\n", "\n");
        text = HtmlComment().Replace(text, "");
        text = NoResponse().Replace(text, "");
        Clean = text.Trim();

        CodeBlocks = CodeFence().Matches(Clean).Select(m => m.Groups[1].Value.Trim()).ToList();

        var sections = new List<(string, string)>();
        string? heading = null;
        var buffer = new List<string>();
        var inFence = false;
        foreach (var line in Clean.Split('\n'))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) inFence = !inFence;
            var (label, inline) = inFence ? (null, null) : HeadingOf(line);
            if (label is not null)
            {
                if (heading is not null) sections.Add((heading, string.Join('\n', buffer).Trim()));
                heading = label;
                buffer.Clear();
                if (!string.IsNullOrWhiteSpace(inline)) buffer.Add(inline);
            }
            else buffer.Add(line);
        }
        if (heading is not null) sections.Add((heading, string.Join('\n', buffer).Trim()));
        Sections = sections;

        var prose = Clean.Split('\n')
            .Where(l => !Heading().IsMatch(l) && !Checklist().IsMatch(l) && !EmptyField().IsMatch(l))
            .Select(l => l.Trim());
        Prose = string.Join('\n', prose).Trim();
    }

    /// <summary>
    /// A heading: a markdown "# Heading", a line that is only a bold label ("**Expected behavior**"),
    /// or a short label followed by a colon ("Steps to reproduce:", "_Expected_: it works").
    /// Returns the lower-case label and any text after the colon.
    /// </summary>
    private static (string? Label, string? Inline) HeadingOf(string line)
    {
        if (Heading().Match(line) is { Success: true } h)
            return (Normalize(h.Groups[1].Value), null);
        if (BoldLine().Match(line) is { Success: true } b)
            return (Normalize(b.Groups[1].Value), null);
        if (LabelLine().Match(line) is { Success: true } l && l.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 5)
            return (Normalize(l.Groups[1].Value), l.Groups[2].Value.Trim());
        return (null, null);
    }

    private static string Normalize(string label) => label.Trim().Trim('*', '_', ' ').TrimEnd(':', '：').Trim().ToLowerInvariant();

    /// <summary>
    /// Whether the reporter's own words (code, links and logs removed) look like English.
    /// The rule-based checks read English phrasing, so they do not judge other languages.
    /// False when most letters are outside the Latin script, or when common English words are
    /// rare (for example a report in Portuguese).
    /// </summary>
    public bool LooksEnglish
    {
        get
        {
            var words = CodeFence().Replace(Title + "\n" + Prose, " ");
            words = InlineCodeOrLink().Replace(words, " ");
            var letters = words.Where(char.IsLetter).ToList();
            if (letters.Count > 0 && letters.Count(c => c > '\u024F') > letters.Count * 0.3) return false;
            var tokens = Word().Matches(words).Select(m => m.Value.ToLowerInvariant()).ToList();
            if (tokens.Count < 15) return true;
            return tokens.Count(EnglishWords.Contains) >= tokens.Count * 0.05;
        }
    }

    private static readonly HashSet<string> EnglishWords =
    [
        "the", "is", "it", "to", "and", "of", "when", "not", "this", "that", "with", "for", "but", "be",
        "are", "was", "after", "does", "doesn't", "have", "has", "from", "can", "should", "would",
        "there", "what", "which", "you", "my", "we", "if", "using", "an", "or", "seems", "should",
    ];

    /// <summary>
    /// Content of the first section whose heading contains any of the keywords.
    /// Returns null if no such section exists, "" if it exists but is empty.
    /// </summary>
    public string? Section(params string[] keywords)
    {
        foreach (var (h, c) in Sections)
            if (keywords.Any(k => h.Contains(k, StringComparison.Ordinal))) return c;
        return null;
    }

    /// <summary>
    /// The heading of a template field for this item that was left blank, or null. Every section
    /// whose heading contains one of the keywords must be blank: if the reporter answered the
    /// question under another matching heading, nothing was skipped.
    /// </summary>
    public string? BlankField(params string[] keywords)
    {
        var matching = Sections.Where(s => keywords.Any(k => s.Heading.Contains(k, StringComparison.Ordinal))).ToList();
        if (matching.Count == 0 || !matching.All(s => BlankValue().IsMatch(s.Content))) return null;
        return matching[0].Heading;
    }

    /// <summary>
    /// Number of letters or digits the reporter wrote (title excluded). A Chinese, Japanese or
    /// Korean character carries about as much as a short word, so it counts three times.
    /// </summary>
    public int SubstantiveLength => Prose.Where(char.IsLetterOrDigit).Sum(c => c is >= '\u2E80' and <= '\uD7FF' ? 3 : 1);

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex HtmlComment();
    // Nothing, or a placeholder: "N/A", "-", "...", "TBD", "none", or empty numbered steps "1.\n2.\n3.".
    [GeneratedRegex(@"^\s*(n/?a|none|-+|\.{2,}|…|tbd|todo|(\d+[.)]\s*)+)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex BlankValue();
    [GeneratedRegex(@"^\s*_?No response_?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex NoResponse();
    // Headings are short; a 100+ character "heading" is a malformed body, not a section title.
    [GeneratedRegex(@"^\s{0,3}#{1,6}\s+(.{1,100}?)\s*#*\s*$")]
    private static partial Regex Heading();
    // "**Expected behavior**" or "__Steps__:" alone on a line.
    [GeneratedRegex(@"^\s{0,3}(?:\*\*|__)([^*_\n]{2,60}?)(?:\*\*|__)\s*[:：]?\s*$")]
    private static partial Regex BoldLine();
    // "Steps to Reproduce:", "**Version**: 1.2", "_Expected_: it works".
    [GeneratedRegex(@"^\s{0,3}(?:\*\*|__|\*|_)?([A-Za-z][A-Za-z /'()-]{1,40}?)(?:\*\*|__|\*|_)?\s*[:：]\s*(?:\*\*|__)?(?!//)(.*)$")]
    private static partial Regex LabelLine();
    [GeneratedRegex(@"^\s*[-*]\s*\[[ xX✅❌]*\]")]
    private static partial Regex Checklist();
    // Unfilled template fields: "VS Code Version:", "Yes/No", bare list markers "1." or "-".
    [GeneratedRegex(@"^\s*([-*]|\d+[.)]|[\w .()/'?-]{1,60}:|yes\s*/\s*no|[\w .()/'?-]{1,60}:\s*yes\s*/\s*no)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex EmptyField();
    [GeneratedRegex(@"```[^\n]*\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex CodeFence();
    [GeneratedRegex(@"`[^`\n]*`|https?://\S+|<[^>\n]+>")]
    private static partial Regex InlineCodeOrLink();
    [GeneratedRegex(@"[\p{L}']+")]
    private static partial Regex Word();
}
