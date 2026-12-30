using Confluent.Kafka;
using LinkTracker.Bot.Infrastructure.Abstractions.Kafka;
using LinkTracker.Bot.Application.Telemetry.Abstractions;
using LinkTracker.Bot.Infrastructure.Clients.Kafka;
using LinkTracker.Bot.Infrastructure.Configuration.Kafka;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LinkTracker.Tests.Bot.Unit.Infrastructure.Clients.Kafka;

[Trait("Module", "Bot")]
[Trait("Category", "Unit")]
public sealed class LinkUpdatesKafkaConsumerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedHandling_RewindsBeforeNextPoll(bool throws)
    {
        var consumer = Substitute.For<IConsumer<string, byte[]>>();
        var handler = Substitute.For<ILinkUpdatesKafkaMessageHandler>();
        var record = new ConsumeResult<string, byte[]> { Topic = "updates", Partition = 2, Offset = 42 };
        var rewound = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        consumer.Consume(Arg.Any<TimeSpan>()).Returns(record);
        consumer.When(c => c.Seek(record.TopicPartitionOffset)).Do(_ => rewound.TrySetResult());
        handler.HandleAsync(record, Arg.Any<CancellationToken>())
            .Returns(_ => throws ? Task.FromException<bool>(new InvalidOperationException()) : Task.FromResult(false));
        using var service = new LinkUpdatesKafkaConsumer(
            consumer, handler, Options.Create(new LinkUpdatesKafkaOptions()),
            Substitute.For<IBotMetrics>(), NullLogger<LinkUpdatesKafkaConsumer>.Instance);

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
