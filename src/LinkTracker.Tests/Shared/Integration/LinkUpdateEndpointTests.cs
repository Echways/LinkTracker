using System.Net;
using System.Net.Http.Json;
using LinkTracker.Bot.Application.Updates.Abstractions;
using LinkTracker.Bot.Presentation.BotApi.Endpoints;
using LinkTracker.Shared.Contracts.Bot;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LinkTracker.Tests.Shared.Integration;

[Trait("Module", "Shared")]
[Trait("Category", "Integration")]
public sealed class LinkUpdateEndpointTests
{
    [Theory]
    [InlineData(0, "https://example.org", true, HttpStatusCode.OK)]
    [InlineData(-1, "https://example.org", true, HttpStatusCode.BadRequest)]
    [InlineData(1, null, true, HttpStatusCode.BadRequest)]
    [InlineData(1, "https://example.org", false, HttpStatusCode.BadRequest)]
    public async Task Post_ValidatesBeforeNotifying(int id, string? url, bool hasRecipients, HttpStatusCode expected)
    {
        var notifier = Substitute.For<ILinkUpdateNotifier>();
        using var server = new TestServer(new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddRouting();
                services.AddSingleton(notifier);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseEndpoints(endpoints => endpoints.MapBotApi());
            }));
        using var client = server.CreateClient();
        using var response = await client.PostAsJsonAsync("/updates",
            new { id, url, tgChatIds = hasRecipients ? new[] { 123 } : null });

        Assert.Equal(expected, response.StatusCode);
        await notifier.Received(expected == HttpStatusCode.OK ? 1 : 0)
            .NotifyAsync(Arg.Any<LinkUpdate>(), Arg.Any<CancellationToken>());
    }
}
