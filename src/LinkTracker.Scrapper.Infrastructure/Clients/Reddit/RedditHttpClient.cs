using System.Diagnostics;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Application.Clients.Reddit;
using LinkTracker.Scrapper.Application.Clients.Reddit.Contracts;
using LinkTracker.Scrapper.Infrastructure.Telemetry;

namespace LinkTracker.Scrapper.Infrastructure.Clients.Reddit;

public sealed class RedditHttpClient(HttpClient httpClient, ScrapperMetrics metrics) : IRedditClient
{
    private const string Scope = "external_source";
    private const string ScopeType = "reddit.com";
    private const int PageSize = 100;

    public async Task<IReadOnlyList<RedditPostResponse>> GetNewPostsAsync(
        string subreddit,
        DateTimeOffset? since = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            var path = $"/r/{subreddit}/new?limit={PageSize}";
            var next = path;
            var cursors = new HashSet<string>();
            var posts = new List<RedditPostResponse>();
            while (true)
            {
                using var response = await httpClient.GetAsync(next, ct);
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadFromJsonAsync<RedditListingEnvelope<RedditPostResponse>>(ct)
                    ?? throw new InvalidOperationException("Reddit returned an empty response body.");
                posts.AddRange(body.Data.Children.Select(x => x.Data));
                var after = body.Data.After;
                if (since is null || string.IsNullOrEmpty(after) || posts.Count == 0 || posts[^1].CreatedAt < since)
                {
                    return posts.DistinctBy(x => x.Id).ToArray();
                }

                if (!cursors.Add(after))
                {
                    throw new InvalidOperationException("Reddit pagination did not advance.");
                }

                next = $"{path}&after={Uri.EscapeDataString(after)}";
            }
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
