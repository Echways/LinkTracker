using System.Net;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Infrastructure.Clients.GitHub;
using LinkTracker.Scrapper.Infrastructure.Clients.Reddit;
using LinkTracker.Scrapper.Infrastructure.Clients.StackOverflow;
using LinkTracker.Scrapper.Infrastructure.Telemetry;

namespace LinkTracker.Tests.Scrapper.Unit.Infrastructure.Clients;

[Trait("Module", "Scrapper")]
[Trait("Category", "Unit")]
public sealed class SourcePaginationTests
{
    private static readonly DateTimeOffset Cursor = DateTimeOffset.FromUnixTimeSeconds(100);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GitHub_ContinuesAcrossCursorSecondAndDeduplicates(bool issues)
    {
        using var client = CreateClient(query =>
        {
            Assert.Contains("sort=created", query);
            var first = query.EndsWith("&page=1", StringComparison.Ordinal);
            return Enumerable.Range(first ? 1 : 100, first ? 100 : 2)
                .Select(id => new { id, created_at = Cursor });
        });
        var source = new GitHubHttpClient(client, new ScrapperMetrics());

        var ids = issues
            ? (await source.GetIssuesAsync("owner", "repo", Cursor)).Select(x => x.Id)
            : (await source.GetPullRequestsAsync("owner", "repo", Cursor)).Select(x => x.Id);

        Assert.Equal(Enumerable.Range(1, 101).Select(x => (long)x), ids);
    }

    [Fact]
    public async Task Reddit_UsesEscapedContinuationAndStopsAfterOlderPost()
    {
        var calls = 0;
        using var client = CreateClient(query =>
        {
            if (++calls == 2)
            {
                Assert.Contains("after=a%26b", query);
            }

            return new
            {
                data = new
                {
                    after = "a&b",
                    children = new[] { new { data = new { id = calls.ToString(), created_utc = 101 - calls } } }
                }
            };
        });

        var posts = await new RedditHttpClient(client, new ScrapperMetrics()).GetNewPostsAsync("test", Cursor);
        Assert.Equal(["1", "2"], posts.Select(x => x.Id));
    }

    [Fact]
    public async Task StackOverflow_UsesHasMoreAndBoundsHistory()
    {
        using var client = CreateClient(query =>
        {
            Assert.Contains("fromdate=100", query);
            var first = query.EndsWith("&page=1", StringComparison.Ordinal);
            return new { has_more = first, items = new[] { new { comment_id = first ? 2 : 1 } } };
        });
        var source = new StackOverflowHttpClient(client, new ScrapperMetrics());

        Assert.Equal([2L, 1L], (await source.GetCommentsAsync(42, Cursor)).Select(x => x.CommentId));
    }

    [Fact]
    public async Task StackOverflow_RepeatedPageFailsInsteadOfAdvancingCursor()
    {
        using var client = CreateClient(_ => new { has_more = true, items = new[] { new { answer_id = 1 } } });
        var source = new StackOverflowHttpClient(client, new ScrapperMetrics());

        await Assert.ThrowsAsync<InvalidOperationException>(() => source.GetAnswersAsync(42, Cursor));
    }

    private static HttpClient CreateClient(Func<string, object> page)
    {
        return new HttpClient(new Handler(page)) { BaseAddress = new Uri("https://example.org") };
    }

    private sealed class Handler(Func<string, object> page) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(page(request.RequestUri!.Query)) };
            return Task.FromResult(response);
        }
    }
}
