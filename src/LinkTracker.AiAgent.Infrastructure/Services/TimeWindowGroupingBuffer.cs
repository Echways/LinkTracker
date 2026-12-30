using LinkTracker.AiAgent.Application.Abstractions;
using LinkTracker.AiAgent.Infrastructure.Configuration.AiAgent;
using LinkTracker.Shared.Contracts.AiAgent;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Infrastructure.Services;

internal sealed class TimeWindowGroupingBuffer(IOptions<AiAgentOptions> options, TimeProvider clock) : IGroupingBuffer
{
    private readonly Dictionary<long, (List<BufferedLinkUpdate> Updates, long WindowStart)> _buckets = [];
    private readonly List<GroupingBucket> _ready = [];
    private readonly Lock _lock = new();

    public void Add(long tgChatId, ProcessedLinkUpdate update, IMessageAck ack)
    {
        var windowMs = options.Value.Grouping.WindowMs;

        ack.Retain();

        var buffered = new BufferedLinkUpdate(update, ack);

        lock (_lock)
        {
            var now = clock.GetTimestamp();
            if (_buckets.TryGetValue(tgChatId, out var bucket))
            {
                var elapsed = clock.GetElapsedTime(bucket.WindowStart, now).TotalMilliseconds;

                if (elapsed < windowMs)
                {
                    bucket.Updates.Add(buffered);
                    return;
                }

                _ready.Add(new GroupingBucket(tgChatId, bucket.Updates));
            }

            _buckets[tgChatId] = ([buffered], now);
        }
    }

    public IReadOnlyList<GroupingBucket> Flush(bool force = false)
    {
        var windowMs = options.Value.Grouping.WindowMs;
        var result = new List<GroupingBucket>();

        lock (_lock)
        {
            var now = clock.GetTimestamp();
            result.AddRange(_ready);
            _ready.Clear();

            var expiredKeys = _buckets
                .Where(kv => force || clock.GetElapsedTime(kv.Value.WindowStart, now).TotalMilliseconds >= windowMs)
                .Select(kv => kv.Key)
                .ToList();

            foreach (var key in expiredKeys)
            {
                result.Add(new GroupingBucket(key, _buckets[key].Updates));
                _buckets.Remove(key);
            }
        }

        return result;
    }

    public void Requeue(GroupingBucket bucket)
    {
        lock (_lock)
        {
            // The closed window still owns its acknowledgements. Retry it intact.
            _ready.Add(bucket);
        }
    }
}
