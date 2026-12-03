using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Application;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Application;

/// <summary>The admin's <c>POST /test</c> route, against the stub Discord server.</summary>
public sealed class DiscordEndpointTests
{
    /// <summary>Builds a call of the admin panel.</summary>
    /// <param name="harness">The harness whose store the call carries.</param>
    /// <param name="area">The panel.</param>
    /// <param name="route">The route.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(PluginHarness harness, PluginArea area = PluginArea.Admin, string route = DiscordNotificationPlugin.TestRoute)
    {
        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "admin" },
            Host = new PlainHostApi(),
            Store = harness.Store,
            Headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
            Body = ReadOnlyMemory<byte>.Empty,
            ContentType = null,
        };
    }

    /// <summary>The test posts the fixed test message with mentions suppressed and answers the message id.</summary>
    [Fact]
    public async Task Test_PostsTheTestMessage()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);

        var reply = await harness.Plugin().HandleAsync(Call(harness), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        var request = Assert.Single(harness.Server.Requests);
        Assert.Contains(DiscordNotifier.TestMessage, request.Body, StringComparison.Ordinal);
        Assert.Contains("\"allowed_mentions\":{\"parse\":[]}", request.Body, StringComparison.Ordinal);
    }

    /// <summary>A refusal answers 502 with a fixed text that holds neither the token nor Discord's text.</summary>
    [Fact]
    public async Task Test_Refused_AnswersWithoutSecretsOrDiscordText()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.NotFound, DiscordSamples.UnknownWebhook);

        var reply = await harness.Plugin().HandleAsync(Call(harness), CancellationToken.None);

        Assert.Equal(502, reply.Status);
        Assert.Equal("discord_refused", reply.Code);
        Assert.DoesNotContain(DiscordSamples.WebhookToken, reply.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("Unknown Webhook", reply.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A rate limit longer than the short back off answers 503.</summary>
    [Fact]
    public async Task Test_RateLimited_AnswersBusy()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, (HttpStatusCode)429, DiscordSamples.RateLimited("64.57"));

        var reply = await harness.Plugin().HandleAsync(Call(harness), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Equal("discord_busy", reply.Code);
    }

    /// <summary>Without a webhook the test answers 409 and posts nothing.</summary>
    [Fact]
    public async Task Test_NotConfigured_Answers409()
    {
        var harness = new PluginHarness().With("webhook_url", null);

        var reply = await harness.Plugin().HandleAsync(Call(harness), CancellationToken.None);

        Assert.Equal(409, reply.Status);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>Any other route, and the client area, is not found.</summary>
    [Fact]
    public async Task UnknownRoute_IsNotFound()
    {
        var harness = new PluginHarness();

        var other = await harness.Plugin().HandleAsync(Call(harness, route: "/status"), CancellationToken.None);
        var client = await harness.Plugin().HandleAsync(Call(harness, PluginArea.Client), CancellationToken.None);

        Assert.Equal(404, other.Status);
        Assert.Equal(404, client.Status);
        Assert.Empty(harness.Server.Requests);
    }
}
