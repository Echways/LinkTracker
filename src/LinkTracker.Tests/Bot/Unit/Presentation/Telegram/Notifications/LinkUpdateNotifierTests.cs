using LinkTracker.Tests.Bot.Unit.Support;
using LinkTracker.Bot.Application.Telemetry.Abstractions;
using LinkTracker.Bot.Presentation.Telegram.Notifications;
using LinkTracker.Shared.Contracts.AiAgent;
using LinkTracker.Shared.Contracts.Bot;
using NSubstitute;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Bot.Unit.Presentation.Telegram.Notifications;

[Trait("Module", "Bot")]
[Trait("Category", "Unit")]
public sealed class LinkUpdateNotifierTests
{
    private static readonly Uri Url = new("https://github.com/dotnet/runtime");

    [Theory]
    [InlineData(LinkUpdatePriority.High, "‼️ Important update on the link:")]
    [InlineData(LinkUpdatePriority.Medium, "Update on the link:")]
    [InlineData(LinkUpdatePriority.Low, "Minor update on the link:")]
    public async Task NotifyAsync_RendersHeaderMatchingPriority(
        LinkUpdatePriority priority,
        string expectedHeader)
    {
        var (botClient, sentTexts) = CreateBotClient();
        var sut = new LinkUpdateNotifier(botClient, TestLocalization.CreateLanguages(), TestLocalization.Localizer, Substitute.For<IBotMetrics>());

        await sut.NotifyAsync(
            new LinkUpdate { Id = 1, Url = Url, Description = "Новый issue", TgChatIds = [42], Priority = priority },
            CancellationToken.None);

        var text = Assert.Single(sentTexts);

        Assert.StartsWith(expectedHeader, text, StringComparison.Ordinal);
        Assert.Contains("Новый issue", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotifyAsync_WhenPriorityIsNotSet_UsesNeutralHeader()
    {
        var (botClient, sentTexts) = CreateBotClient();
        var sut = new LinkUpdateNotifier(botClient, TestLocalization.CreateLanguages(), TestLocalization.Localizer, Substitute.For<IBotMetrics>());

        await sut.NotifyAsync(
            new LinkUpdate { Id = 1, Url = Url, Description = "Новый issue", TgChatIds = [42] },
            CancellationToken.None);

        Assert.StartsWith("Update on the link:", Assert.Single(sentTexts), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotifyAsync_WhenSystemReport_SendsDescriptionAsIsWithoutHeader()
    {
        var (botClient, sentTexts) = CreateBotClient();
        var sut = new LinkUpdateNotifier(botClient, TestLocalization.CreateLanguages(), TestLocalization.Localizer, Substitute.For<IBotMetrics>());

        await sut.NotifyAsync(
            new LinkUpdate
            {
                Id = 0,
                Url = Url,
                Description = "Не удалось проверить часть ссылок",
                TgChatIds = [42],
                Priority = LinkUpdatePriority.High,
                Kind = LinkUpdateKind.SystemReport
            },
            CancellationToken.None);

        var text = Assert.Single(sentTexts);

        Assert.Equal("Не удалось проверить часть ссылок", text);
    }

    [Theory]
    [InlineData(4096, 1)]
    [InlineData(4097, 2)]
    [InlineData(8193, 3)]
    public async Task NotifyAsync_SplitsLongReportsWithoutBreakingEmoji(int length, int expected)
    {
        var (client, sent) = CreateBotClient();
        var sut = new LinkUpdateNotifier(client, TestLocalization.CreateLanguages(), TestLocalization.Localizer, Substitute.For<IBotMetrics>());
        var text = new string('a', 4095) + (length == 4096 ? "!" : "😀" + new string('b', length - 4097));

        await sut.NotifyAsync(new LinkUpdate { Url = Url, Description = text, TgChatIds = [42], Kind = LinkUpdateKind.SystemReport });

        Assert.Equal(expected, sent.Count);
        Assert.Equal(text, string.Concat(sent));
        Assert.All(sent, part =>
        {
            Assert.InRange(part.Length, 1, 4096);
            Assert.False(char.IsHighSurrogate(part[^1]));
        });
    }

    private static (ITelegramBotClient BotClient, List<string> SentTexts) CreateBotClient()
    {
        var botClient = Substitute.For<ITelegramBotClient>();
        var sentTexts = new List<string>();

        botClient
            .SendRequest(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                sentTexts.Add(call.Arg<SendMessageRequest>().Text);
                return Task.FromResult(new Message());
            });

        return (botClient, sentTexts);
    }
}
