using Confluent.Kafka;
using LinkTracker.AiAgent.Application.Abstractions;
using LinkTracker.AiAgent.Application.Telemetry.Abstractions;
using LinkTracker.AiAgent.Infrastructure.Clients.Kafka;
using LinkTracker.AiAgent.Infrastructure.Configuration.Kafka;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LinkTracker.Tests.AiAgent.Unit.Infrastructure.Clients.Kafka;

[Trait("Module", "AiAgent")]
[Trait("Category", "Unit")]
public sealed class RawUpdatesKafkaConsumerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedHandling_RewindsBeforeNextPoll(bool throws)
    {
        var consumer = Substitute.For<IConsumer<string, byte[]>>();
        var handler = Substitute.For<IRawUpdatesKafkaMessageHandler>();
        var record = new ConsumeResult<string, byte[]> { Topic = "updates", Partition = 2, Offset = 42 };
        var rewound = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        consumer.Consume(Arg.Any<TimeSpan>()).Returns(record);
        consumer.When(c => c.Seek(record.TopicPartitionOffset)).Do(_ => rewound.TrySetResult());
        handler.HandleAsync(record, Arg.Any<IMessageAck>(), Arg.Any<CancellationToken>())
            .Returns(_ => throws ? Task.FromException<bool>(new InvalidOperationException()) : Task.FromResult(false));
        using var service = new RawUpdatesKafkaConsumer(
            consumer, handler, new KafkaOffsetTracker(), Options.Create(new RawUpdatesKafkaOptions()),
            Substitute.For<IAiAgentMetrics>(), NullLogger<RawUpdatesKafkaConsumer>.Instance);

        await service.StartAsync(CancellationToken.None);
        try
        {
            await rewound.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }

        consumer.Received(1).Consume(Arg.Any<TimeSpan>());
        consumer.DidNotReceive().Commit(record);
    }
}
