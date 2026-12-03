using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Application;

/// <summary>The admin's Test Connection: it reads the webhook and posts nothing.</summary>
public sealed class DiscordConnectionStatusTests
{
    /// <summary>A webhook Discord knows is healthy, and nothing is posted.</summary>
    [Fact]
    public async Task Status_KnownWebhook_IsHealthy()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Get, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.Webhook);

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Equal(0, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A deleted webhook is unavailable, and the detail holds no token.</summary>
    [Fact]
    public async Task Status_UnknownWebhook_IsUnavailable()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Get, DiscordSamples.WebhookPath, HttpStatusCode.NotFound, DiscordSamples.UnknownWebhook);

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain(DiscordSamples.WebhookToken, report.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A rate limited check is degraded, not unavailable.</summary>
    [Fact]
    public async Task Status_RateLimited_IsDegraded()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Get, DiscordSamples.WebhookPath, (HttpStatusCode)429, DiscordSamples.RateLimited("1.5"));

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Degraded, report.Health);
    }

    /// <summary>A missing webhook is unavailable without a call.</summary>
    [Fact]
    public async Task Status_NotConfigured_IsUnavailable()
    {
        var harness = new PluginHarness().With("webhook_url", null);

        var report = await harness.Plugin().GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Empty(harness.Server.Requests);
    }
}
