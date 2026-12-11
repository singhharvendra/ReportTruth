using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ReportTruth.Core;
using ReportTruth.GitHub;

// reporttruth triage [--input <file>|-] [--format json|comment] [--require-repro-link] [--ask-on blank-fields|inferred] [--label-prefix <p>]
// reporttruth replay <dir> [--out <file.csv>]
// reporttruth action    (GitHub Action entry point; reads GITHUB_* and INPUT_* variables)
// Exit codes: 0 ok, 1 action failure, 2 usage or input error.
// Only `action` touches GitHub, and only to comment and label. Nothing ever closes an issue.

var json = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
};

try
{
    if (args.Length == 0 || args[0] is "-h" or "--help") return Usage();
    var opts = new TriageOptions
    {
        RequireReproLink = args.Contains("--require-repro-link"),
        AskOn = Arg("--ask-on") == "inferred" ? AskPolicy.Inferred : AskPolicy.BlankFields,
        LabelPrefix = Arg("--label-prefix") ?? new TriageOptions().LabelPrefix,
    };
    switch (args[0])
    {
        case "action":
            return await new ActionRunner(Environment.GetEnvironmentVariable, Console.Out).RunAsync();
        case "triage":
        {
            var path = Arg("--input") ?? "-";
            var text = path == "-" ? Console.In.ReadToEnd() : File.ReadAllText(path);
            var result = Triage.Run(ParseIssue(text), opts);
            if ((Arg("--format") ?? "json") == "comment") Console.Write(result.Comment ?? "");
            else Console.WriteLine(JsonSerializer.Serialize(result, json));
            return 0;
        }
        case "replay" when args.Length > 1:
        {
            var rows = new List<string> { "file,kind,kind_reason,verdict,missing_required,missing_optional,labels" };
            foreach (var file in Directory.EnumerateFiles(args[1], "*.json").Order())
            {
                var r = Triage.Run(ParseIssue(File.ReadAllText(file)), opts);
                string Ids(bool req) => string.Join(';', r.Missing.Where(f => f.Required == req).Select(f => f.Id));
                rows.Add(string.Join(',', Csv(Path.GetFileNameWithoutExtension(file)), Csv(r.Kind.ToString()),
                    Csv(r.KindReason), Csv(r.Verdict.ToString()), Csv(Ids(true)), Csv(Ids(false)), Csv(string.Join(';', r.SuggestedLabels))));
            }
            var output = string.Join('\n', rows) + "\n";
            if (Arg("--out") is { } outFile) File.WriteAllText(outFile, output); else Console.Write(output);
            Console.Error.WriteLine($"replayed {rows.Count - 1} issues");
            return 0;
        }
        default:
            return Usage();
    }
}
catch (HttpRequestException e)
{
    Console.Error.WriteLine($"::error::reporttruth: {e.Message}");
    return 1;
}
catch (Exception e) when (e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"reporttruth: {e.Message}");
    return 2;
}

string? Arg(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string Csv(string s) => s.Contains(',') || s.Contains('"') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

// Accepts a GitHub webhook payload ({"issue": {...}}), a REST issue object, or the dataset cache
// format (labels as plain strings).
static IssueInput ParseIssue(string text)
{
    var root = JsonNode.Parse(text) as JsonObject ?? throw new InvalidDataException("input is not a JSON object");
    var issue = root["issue"] as JsonObject ?? root;
    var title = issue["title"]?.GetValue<string>() ?? throw new InvalidDataException("input has no 'title'");
    var body = issue["body"]?.GetValue<string>();
    var labels = (issue["labels"] as JsonArray ?? [])
        .Select(l => l is JsonObject o ? o["name"]?.GetValue<string>() : l?.GetValue<string>())
        .OfType<string>().ToArray();
    return new IssueInput(title, body, labels);
}

static int Usage()
{
    Console.Error.WriteLine("""
        ReportTruth: completeness triage for bug and security reports (never closes issues).

        usage:
          reporttruth triage [--input <file>|-] [--format json|comment] [--require-repro-link] [--ask-on blank-fields|inferred] [--label-prefix <p>]
          reporttruth replay <dir-of-issue-json> [--out <file.csv>]
          reporttruth action      (inside GitHub Actions)
        """);
    return 2;
}
