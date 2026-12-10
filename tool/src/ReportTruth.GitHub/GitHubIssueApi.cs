using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ReportTruth.GitHub;

/// <summary>The only GitHub operations ReportTruth can perform.</summary>
public interface IIssueApi
{
    Task<IReadOnlyList<IssueComment>> ListCommentsAsync(IssueRef issue, CancellationToken ct = default);
    Task CreateCommentAsync(IssueRef issue, string body, CancellationToken ct = default);
    Task UpdateCommentAsync(IssueRef issue, long commentId, string body, CancellationToken ct = default);
    Task AddLabelsAsync(IssueRef issue, IReadOnlyList<string> labels, CancellationToken ct = default);
    Task RemoveLabelAsync(IssueRef issue, string label, CancellationToken ct = default);
}

/// <summary>GitHub REST implementation. Uses only the comments and labels endpoints.</summary>
public sealed class GitHubIssueApi(HttpClient http) : IIssueApi
{
    public static GitHubIssueApi Create(string token, string apiUrl = "https://api.github.com")
    {
        var http = new HttpClient { BaseAddress = new Uri(apiUrl.TrimEnd('/') + "/") };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("reporttruth-action", "0.1"));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return new GitHubIssueApi(http);
    }

    private static string Base(IssueRef i) => $"repos/{Uri.EscapeDataString(i.Owner)}/{Uri.EscapeDataString(i.Repo)}/issues";

    public async Task<IReadOnlyList<IssueComment>> ListCommentsAsync(IssueRef issue, CancellationToken ct = default)
    {
        var all = new List<IssueComment>();
        for (var page = 1; page <= 10; page++)   // up to 1,000 comments
        {
            using var res = await http.GetAsync($"{Base(issue)}/{issue.Number}/comments?per_page=100&page={page}", ct);
            await EnsureOk(res, "list comments", ct);
            var arr = await res.Content.ReadFromJsonAsync<JsonArray>(ct) ?? [];
            foreach (var c in arr.OfType<JsonObject>())
                all.Add(new IssueComment(
                    c["id"]!.GetValue<long>(),
                    c["body"]?.GetValue<string>() ?? "",
                    c["user"]?["type"]?.GetValue<string>() == "Bot"));
            if (arr.Count < 100) break;
        }
        return all;
    }

    public async Task CreateCommentAsync(IssueRef issue, string body, CancellationToken ct = default)
    {
        using var res = await http.PostAsJsonAsync($"{Base(issue)}/{issue.Number}/comments", new { body }, ct);
        await EnsureOk(res, "create comment", ct);
    }

    public async Task UpdateCommentAsync(IssueRef issue, long commentId, string body, CancellationToken ct = default)
    {
        using var res = await http.PatchAsJsonAsync($"{Base(issue)}/comments/{commentId}", new { body }, ct);
        await EnsureOk(res, "update comment", ct);
    }

    public async Task AddLabelsAsync(IssueRef issue, IReadOnlyList<string> labels, CancellationToken ct = default)
    {
        using var res = await http.PostAsJsonAsync($"{Base(issue)}/{issue.Number}/labels", new { labels }, ct);
        await EnsureOk(res, "add labels", ct);
    }

    public async Task RemoveLabelAsync(IssueRef issue, string label, CancellationToken ct = default)
    {
        using var res = await http.DeleteAsync($"{Base(issue)}/{issue.Number}/labels/{Uri.EscapeDataString(label)}", ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return; // already gone
        await EnsureOk(res, "remove label", ct);
    }

    private static async Task EnsureOk(HttpResponseMessage res, string what, CancellationToken ct)
    {
        if (res.IsSuccessStatusCode) return;
        var detail = await res.Content.ReadAsStringAsync(ct);
        string? message = null;
        try { message = JsonNode.Parse(detail)?["message"]?.GetValue<string>(); } catch (JsonException) { }
        throw new HttpRequestException($"GitHub API: {what} failed ({(int)res.StatusCode}): {message ?? res.ReasonPhrase}");
    }
}
