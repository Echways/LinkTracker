using LinkTracker.Bot.Application.Commands.Helpers;
using LinkTracker.Bot.Application.Dialogs.Helpers;
using LinkTracker.Bot.Presentation.Telegram.Updates;
using Telegram.Bot.Types;

namespace LinkTracker.Tests.Bot.Unit.Presentation.Telegram;

[Trait("Module", "Bot")]
[Trait("Category", "Unit")]
public sealed class UpdateMapperTests
{
    [Theory]
    [InlineData("/list@TrackerBot\nnews")]
    [InlineData("/list\tnews")]
    [InlineData("/list   news")]
    public void Map_PreservesArguments(string text)
    {
        var request = UpdateMapper.Map(CreateUpdate(text), "trackerbot");
        Assert.NotNull(request);
        Assert.Equal("list", request.Command);
        Assert.True(CommandTextMatcher.Matches(request.Text!, "list"));
        Assert.Equal("news", ArgsExtractor.ExtractArgs(request.Text!));
    }

    [Fact]
    public void Map_IgnoresCommandsForOtherBotsBeforeDialogReset()
    {
        Assert.Null(UpdateMapper.Map(CreateUpdate("/cancel@OtherBot"), "trackerbot"));
    }

    [Fact]
    public void Tags_ReportOverflowWithoutCountingDuplicates()
    {
        var (tags, ignored) = TagParser.ParseCommaSeparated("A,a,b,c,!", 2);
        Assert.Equal(["a", "b"], tags);
        Assert.Equal(["c", "!"], ignored);
    }

    private static Update CreateUpdate(string text)
    {
        return new Update { Message = new Message { Chat = new Chat { Id = 42 }, Text = text } };
    }
}
