using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Application.Clients.GitHub;
using LinkTracker.Scrapper.Application.Clients.GitHub.Contracts;
using LinkTracker.Scrapper.Infrastructure.Telemetry;

namespace LinkTracker.Scrapper.Infrastructure.Clients.GitHub;

public sealed class GitHubHttpClient(HttpClient httpClient, ScrapperMetrics metrics) : IGitHubClient
{
    private const string Scope = "external_source";
    private const string ScopeType = "github.com";
    private const int PageSize = 100;

    public Task<GitHubRepositoryResponse> GetRepositoryAsync(string owner, string repository, CancellationToken ct = default)
    {
        return SendAsync<GitHubRepositoryResponse>($"/repos/{owner}/{repository}", ct);
    }

    public async Task<IReadOnlyList<GitHubIssueResponse>> GetIssuesAsync(
        string owner,
        string repository,
        DateTimeOffset? since = null,
        CancellationToken ct = default)
    {
        var requestUri =
            $"/repos/{owner}/{repository}/issues?state=all&sort=created&direction=desc&per_page={PageSize}";

        if (since is not null)
        {
            // Include events sharing the cursor second even with an exclusive since filter.
            var lowerBound = since.Value > DateTimeOffset.MinValue.AddSeconds(1) ? since.Value.AddSeconds(-1) : since.Value;
            var sinceValue = lowerBound.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            requestUri = $"{requestUri}&since={sinceValue}";
        }

        return await ReadPagesAsync<GitHubIssueResponse>(requestUri, since, x => x.CreatedAt, x => x.Id, ct);
    }

    public async Task<IReadOnlyList<GitHubPullRequestResponse>> GetPullRequestsAsync(
        string owner,
        string repository,
        DateTimeOffset? since = null,
        CancellationToken ct = default)
    {
        return await ReadPagesAsync<GitHubPullRequestResponse>(
            $"/repos/{owner}/{repository}/pulls?state=all&sort=created&direction=desc&per_page={PageSize}",
            since, x => x.CreatedAt, x => x.Id, ct);
    }

    private async Task<IReadOnlyList<T>> ReadPagesAsync<T>(
        string path, DateTimeOffset? since, Func<T, DateTimeOffset> createdAt, Func<T, long> id, CancellationToken ct)
    {
        var items = new List<T>();
        var seen = new HashSet<long>();
        for (var page = 1; ; page++)
        {
            var batch = await SendAsync<List<T>>($"{path}&page={page}", ct);
            var count = items.Count;
            items.AddRange(batch.Where(item => seen.Add(id(item))));
            if (batch.Count < PageSize || since is null || createdAt(batch[^1]) < since)
            {
                return items;
            }

            if (items.Count == count)
            {
                throw new InvalidOperationException("GitHub pagination did not advance.");
            }
        }
    }

    private async Task<T> SendAsync<T>(string requestUri, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            using var response = await httpClient.GetAsync(requestUri, ct);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<T>(ct);
            return body ?? throw new InvalidOperationException("GitHub returned an empty response body.");
        }
        catch
        {
            metrics.Errors.Add(
                1,
                new KeyValuePair<string, object?>("scope", Scope),
                new KeyValuePair<string, object?>("scope_type", ScopeType),
                new KeyValuePair<string, object?>("reason", "exception"));
            throw;
        }
        finally
        {
            metrics.RequestDuration.Record(
                sw.Elapsed.TotalMilliseconds,
                new KeyValuePair<string, object?>("scope", Scope),
                new KeyValuePair<string, object?>("scope_type", ScopeType));
        }
    }
}
