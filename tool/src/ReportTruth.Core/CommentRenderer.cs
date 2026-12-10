using System.Text;

namespace ReportTruth.Core;

/// <summary>
/// Renders the single issue comment. Polite, specific, never says "invalid" or "AI",
/// shows what was checked and why, and states that a maintainer decides (U1.3, U1.6).
/// </summary>
public static class CommentRenderer
{
    public static string Render(ReportKind kind, Verdict verdict, IReadOnlyList<Finding> findings)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Triage.CommentMarker);

        var required = findings.Where(f => f.Required && f.Status == FindingStatus.Missing && f.AskReporter is not null).ToList();
        var optional = findings.Where(f => !f.Required && f.Status == FindingStatus.Missing && f.AskReporter is not null).ToList();

        if (verdict == Verdict.Empty)
        {
            sb.AppendLine("Thanks for opening this issue. It doesn't contain a description yet, so there is nothing for the maintainers to look into.");
            sb.AppendLine();
            sb.AppendLine("Could you edit it to add **" + required.First().AskReporter + "**?");
        }
        else
        {
            sb.AppendLine(kind == ReportKind.Security
                ? "Thanks for the report. To let the maintainers verify it, could you add:"
                : "Thanks for the report. To help the maintainers reproduce it, could you add:");
            sb.AppendLine();
            foreach (var f in required) sb.AppendLine($"- **{f.Title}:** {f.AskReporter}");
            if (optional.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Also helpful, if available:");
                foreach (var f in optional) sb.AppendLine($"- {f.Title}: {f.AskReporter}");
            }
        }

        var info = findings.Where(f => f.Status == FindingStatus.Info).ToList();
        foreach (var f in info)
        {
            sb.AppendLine();
            sb.AppendLine($"> **Note:** {f.Reason}");
        }

        sb.AppendLine();
        sb.AppendLine("You can edit the issue directly. This check runs again when you do.");
        sb.AppendLine();
        sb.AppendLine("<details><summary>What was checked</summary>");
        sb.AppendLine();
        sb.AppendLine("| Check | Result | Why |");
        sb.AppendLine("|---|---|---|");
        foreach (var f in findings)
        {
            var result = f.Status switch
            {
                FindingStatus.Present => "✅ found",
                FindingStatus.Missing => f.Required ? "❌ missing" : "➖ not found (optional)",
                _ => "ℹ️ note",
            };
            var why = Cell(f.Reason) + (f.Evidence is null ? "" : $" Evidence: `{Code(f.Evidence)}`");
            sb.AppendLine($"| {Cell(f.Title)} | {result} | {why} |");
        }
        sb.AppendLine();
        sb.AppendLine("</details>");
        sb.AppendLine();
        sb.Append("<sub>Automated completeness check by ReportTruth. It does not judge whether the problem is real, ")
          .AppendLine("and it never closes issues. A maintainer decides.</sub>");
        return sb.ToString();
    }

    private static string Cell(string s) => s.Replace("|", "\\|").Replace("\n", " ");
    private static string Code(string s) => s.Replace("`", "'").Replace("|", "\\|").Replace("\n", " ");
}
