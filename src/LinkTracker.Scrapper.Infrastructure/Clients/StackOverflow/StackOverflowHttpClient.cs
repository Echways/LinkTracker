using System.Diagnostics;
using System.Net.Http.Json;
using LinkTracker.Scrapper.Application.Clients.StackOverflow;
using LinkTracker.Scrapper.Application.Clients.StackOverflow.Contracts;
using LinkTracker.Scrapper.Infrastructure.Telemetry;

namespace LinkTracker.Scrapper.Infrastructure.Clients.StackOverflow;

public sealed class StackOverflowHttpClient(HttpClient httpClient, ScrapperMetrics metrics) : IStackOverflowClient
{
    private const string Scope = "external_source";
    private const string ScopeType = "stackoverflow.com";
    private const int PageSize = 100;

    public async Task<StackOverflowQuestionResponse?> GetQuestionAsync(long questionId, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            using var response = await httpClient.GetAsync($"/2.3/questions/{questionId}?site=stackoverflow", ct);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<StackOverflowQuestionsEnvelope>(ct);
            return body?.Items.FirstOrDefault();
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

    public Task<IReadOnlyList<StackOverflowAnswerResponse>> GetAnswersAsync(
        long questionId, DateTimeOffset? since = null, CancellationToken ct = default)
    {
        return ReadPagesAsync<StackOverflowAnswersEnvelope, StackOverflowAnswerResponse>(
            $"/2.3/questions/{questionId}/answers", since, x => x.Items, x => x.HasMore, x => x.AnswerId, ct);
    }

    public Task<IReadOnlyList<StackOverflowCommentResponse>> GetCommentsAsync(
        long questionId, DateTimeOffset? since = null, CancellationToken ct = default)
    {
        return ReadPagesAsync<StackOverflowCommentsEnvelope, StackOverflowCommentResponse>(
            $"/2.3/questions/{questionId}/comments", since, x => x.Items, x => x.HasMore, x => x.CommentId, ct);
    }

    private async Task<IReadOnlyList<T>> ReadPagesAsync<TEnvelope, T>(
        string path, DateTimeOffset? since, Func<TEnvelope, IReadOnlyList<T>> items,
        Func<TEnvelope, bool> hasMore, Func<T, long> id, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var query = $"{path}?site=stackoverflow&sort=creation&order=desc&pagesize={PageSize}&filter=withbody";
        if (since is not null)
        {
            query += $"&fromdate={since.Value.ToUnixTimeSeconds()}";
        }

        try
        {
            var result = new List<T>();
            var seen = new HashSet<long>();
            for (var page = 1; ; page++)
            {
                using var response = await httpClient.GetAsync($"{query}&page={page}", ct);
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadFromJsonAsync<TEnvelope>(ct)
                    ?? throw new InvalidOperationException("StackOverflow returned an empty response body.");
                var count = result.Count;
                result.AddRange(items(body).Where(item => seen.Add(id(item))));
                if (!hasMore(body))
                {
                    return result;
                }

                if (result.Count == count)
                {
                    throw new InvalidOperationException("StackOverflow pagination did not advance.");
                }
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