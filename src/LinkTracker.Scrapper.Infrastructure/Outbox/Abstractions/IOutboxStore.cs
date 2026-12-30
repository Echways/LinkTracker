using LinkTracker.Scrapper.Infrastructure.Outbox.Models;
using LinkTracker.Shared.Contracts.Bot;

namespace LinkTracker.Scrapper.Infrastructure.Outbox.Abstractions;

internal interface IOutboxStore
{
    Task AddAsync(LinkUpdate update, CancellationToken ct);

    Task AddRangeAndSetCursorAsync(
        long linkId,
        DateTimeOffset? lastUpdatedAt,
        string? lastEventKey,
        IReadOnlyCollection<LinkUpdate> updates,
        CancellationToken ct);

    Task<IReadOnlyList<OutboxMessage>> ClaimUnprocessedBatchAsync(
        int batchSize,
        int maxRetryCount,
        TimeSpan lockDuration,
        CancellationToken ct);

    Task<bool> MarkProcessedAsync(long id, Guid leaseToken, CancellationToken ct);

    Task<bool> MarkFailedAsync(long id, Guid leaseToken, string error, CancellationToken ct);
}