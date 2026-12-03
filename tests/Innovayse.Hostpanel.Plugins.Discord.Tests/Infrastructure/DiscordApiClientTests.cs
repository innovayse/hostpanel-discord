using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Discord.Infrastructure;
using Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Infrastructure;

/// <summary>The webhook client against the stub Discord server.</summary>
public sealed class DiscordApiClientTests
{
    /// <summary>Builds a client for the sample webhook, whichever allowed host the address names.</summary>
    /// <param name="server">The stub server.</param>
    /// <param name="address">The configured address.</param>
    /// <returns>The client.</returns>
    private static DiscordApiClient Client(StubHttpServer server, string address = DiscordSamples.WebhookUrl)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("integration:discord:webhook_url", address)])
            .Build();
        var time = new FakeTimeProvider();
        return new DiscordApiClient(new HttpClient(server), new PluginHttp(time), new DiscordSettingsReader(configuration).ReadClient(), time);
    }

    /// <summary>An address on discordapp.com is still called on discord.com, the versioned API.</summary>
    [Fact]
    public async Task Execute_LegacyHost_CallsDiscordCom()
    {
        var server = new StubHttpServer();
        server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);
        var address = "https://discordapp.com/api/webhooks/" + DiscordSamples.WebhookId + "/" + DiscordSamples.WebhookToken;

        var sent = await Client(server, address).ExecuteAsync("hello", CancellationToken.None);

        Assert.Equal(DiscordSamples.MessageId, sent.Id);
        var request = Assert.Single(server.Requests);
        Assert.Equal("discord.com", request.Host);
        Assert.StartsWith("DiscordBot (", request.Headers["User-Agent"], StringComparison.Ordinal);
    }

    /// <summary>A 429 carries Discord's <c>retry_after</c>, in seconds with a fraction.</summary>
    [Fact]
    public async Task Execute_RateLimited_ReadsRetryAfterFromTheBody()
    {
        var server = new StubHttpServer();
        server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, (HttpStatusCode)429, DiscordSamples.RateLimited("1.25"), retryAfterSeconds: 2);

        var failure = await Assert.ThrowsAsync<DiscordApiException>(() => Client(server).ExecuteAsync("hello", CancellationToken.None));

        Assert.Equal(DiscordFailureKind.RateLimited, failure.Kind);
        Assert.Equal(TimeSpan.FromSeconds(1.25), failure.RetryAfter);
        Assert.True(failure.IsRetryable);
    }

    /// <summary>A success without a message id is unreadable, not a post.</summary>
    [Fact]
    public async Task Execute_NoMessageId_IsUnreadable()
    {
        var server = new StubHttpServer();
        server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, "{}");

        var failure = await Assert.ThrowsAsync<DiscordApiException>(() => Client(server).ExecuteAsync("hello", CancellationToken.None));

        Assert.Equal(DiscordFailureKind.UnreadableAnswer, failure.Kind);
    }

    /// <summary>A failure's message never holds the token or Discord's text.</summary>
    [Fact]
    public async Task Execute_Refused_MessageHoldsNoSecret()
    {
        var server = new StubHttpServer();
        server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.NotFound, DiscordSamples.UnknownWebhook);

        var failure = await Assert.ThrowsAsync<DiscordApiException>(() => Client(server).ExecuteAsync("hello", CancellationToken.None));

        Assert.Equal(10015, failure.ErrorCode);
        Assert.DoesNotContain(DiscordSamples.WebhookToken, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Unknown Webhook", failure.Message, StringComparison.Ordinal);
    }
}
