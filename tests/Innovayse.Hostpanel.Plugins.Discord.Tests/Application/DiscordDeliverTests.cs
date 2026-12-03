using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Application;

/// <summary>
/// Delivering a message of the host through the plugin's <see cref="INotificationChannelPlugin"/> contract, against the
/// stub Discord server: what is posted, what the host is answered, and that a redelivery never posts a duplicate.
/// </summary>
public sealed class DiscordDeliverTests
{
    /// <summary>The text of the sample staff message, as the host would write it.</summary>
    private const string PaidText = "Invoice INV-1042 was paid.";

    /// <summary>Builds a staff message about invoice INV-1042 with a link into the admin panel.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="text">The text.</param>
    /// <returns>The message.</returns>
    private static NotificationMessage Staff(string eventId = "evt-1", string text = PaidText)
    {
        return NotificationMessage.Create(
            eventId, NotificationEventKinds.InvoicePaid, NotificationAudience.Staff, "en", text, "INV-1042", new Uri(DiscordSamples.InvoiceAdminUrl), null, null, DateTimeOffset.UnixEpoch);
    }

    /// <summary>Reads the JSON body of a request the plugin sent.</summary>
    /// <param name="request">The recorded request.</param>
    /// <returns>The parsed body; the caller disposes it.</returns>
    private static JsonDocument BodyOf(RecordedRequest request)
    {
        return JsonDocument.Parse(request.Body);
    }

    /// <summary>
    /// A staff message is posted once, to discord.com with <c>wait=true</c>, with the host's text and the admin link,
    /// every mention suppressed and no link preview, and is delivered.
    /// </summary>
    [Fact]
    public async Task Deliver_StaffMessage_PostsOnceWithMentionsSuppressed()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.True(result.IsWellFormed());
        var request = Assert.Single(harness.Server.Requests);
        Assert.Equal("discord.com", request.Host);
        Assert.Equal("?wait=true", request.Query);
        using var body = BodyOf(request);
        Assert.Equal(PaidText + " " + DiscordSamples.InvoiceAdminUrl, body.RootElement.GetProperty("content").GetString());
        var mentions = body.RootElement.GetProperty("allowed_mentions");
        Assert.Equal(0, mentions.GetProperty("parse").GetArrayLength());
        Assert.False(mentions.TryGetProperty("users", out _));
        Assert.False(mentions.TryGetProperty("roles", out _));
        Assert.Equal(4, body.RootElement.GetProperty("flags").GetInt32());
        Assert.False(body.RootElement.TryGetProperty("username", out _));
    }

    /// <summary>A configured name is sent as the name the message is posted under.</summary>
    [Fact]
    public async Task Deliver_WithUsername_PostsUnderThatName()
    {
        var harness = new PluginHarness().With("username", "Hostpanel alerts");
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);

        await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        using var body = BodyOf(Assert.Single(harness.Server.Requests));
        Assert.Equal("Hostpanel alerts", body.RootElement.GetProperty("username").GetString());
    }

    /// <summary>The operator's template renders the number and the link.</summary>
    [Fact]
    public async Task Deliver_WithTemplate_RendersTheNumberAndTheLink()
    {
        var harness = new PluginHarness().With("message_template", "Paid: {number} <{link}>");
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);

        await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        using var body = BodyOf(Assert.Single(harness.Server.Requests));
        Assert.Equal("Paid: INV-1042 <" + DiscordSamples.InvoiceAdminUrl + ">", body.RootElement.GetProperty("content").GetString());
    }

    /// <summary>A redelivery of a posted event posts nothing and is answered as delivered.</summary>
    [Fact]
    public async Task Deliver_SameEventTwice_PostsOnce()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);
        var plugin = harness.Plugin();

        await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var again = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, again.Outcome);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A short rate limit is waited out with Discord's <c>retry_after</c>, and the message is posted once.</summary>
    [Fact]
    public async Task Deliver_ShortRateLimit_WaitsAndPostsOnce()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, (HttpStatusCode)429, DiscordSamples.RateLimited("0.5"));
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);
        var plugin = harness.Plugin();

        var result = await harness.RunAsync(() => plugin.DeliverAsync(Staff(), CancellationToken.None));

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.Equal(2, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A long rate limit is not waited out: the host is answered a retry carrying Discord's wait.</summary>
    [Fact]
    public async Task Deliver_LongRateLimit_AnswersARetryWithTheWait()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, (HttpStatusCode)429, DiscordSamples.RateLimited("64.57"), retryAfterSeconds: 65);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(64.57), result.RetryAfter);
        Assert.Equal(FailureReasons.RateLimited, result.Reason);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A rate limit without a JSON body falls back to the <c>Retry-After</c> header.</summary>
    [Fact]
    public async Task Deliver_RateLimitWithoutBody_UsesTheHeader()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, (HttpStatusCode)429, "<html></html>", retryAfterSeconds: 30);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(30), result.RetryAfter);
    }

    /// <summary>A rate limited event delivered again later is posted then, once.</summary>
    [Fact]
    public async Task Deliver_AfterARateLimit_TheRedeliveryPostsOnce()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, (HttpStatusCode)429, DiscordSamples.RateLimited("64.57"));
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);
        var plugin = harness.Plugin();

        var first = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var second = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var third = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, first.Outcome);
        Assert.Equal(NotificationDeliveryOutcome.Delivered, second.Outcome);
        Assert.Equal(NotificationDeliveryOutcome.Delivered, third.Outcome);
        Assert.Equal(2, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A deleted webhook fails the message with Discord's error code and is never posted again.</summary>
    [Fact]
    public async Task Deliver_UnknownWebhook_FailsWithTheCodeAndIsNotRetried()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.NotFound, DiscordSamples.UnknownWebhook);
        var plugin = harness.Plugin();

        var result = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        var again = await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Failed, result.Outcome);
        Assert.Equal("discord_10015", result.Reason);
        Assert.Equal(NotificationDeliveryOutcome.Failed, again.Outcome);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>An invalid body fails with code 50035 and Discord's text never reaches the answer or the log.</summary>
    [Fact]
    public async Task Deliver_InvalidFormBody_FailsWithoutDiscordsText()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.BadRequest, DiscordSamples.InvalidFormBody);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal("discord_50035", result.Reason);
        Assert.DoesNotContain("Invalid Form Body", harness.Logger.AllText, StringComparison.Ordinal);
    }

    /// <summary>A 5xx other than 503 leaves the outcome unknown: the message fails and is never posted again.</summary>
    [Fact]
    public async Task Deliver_ServerError_IsNotPostedAgain()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.InternalServerError, DiscordSamples.ServerError);
        var plugin = harness.Plugin();

        var result = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Failed, result.Outcome);
        Assert.Equal(FailureReasons.OutcomeUnknown, result.Reason);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A dropped connection leaves the outcome unknown and is never posted again.</summary>
    [Fact]
    public async Task Deliver_DroppedConnection_IsNotPostedAgain()
    {
        var harness = new PluginHarness();
        harness.Server.Drop(HttpMethod.Post, DiscordSamples.WebhookPath);
        var plugin = harness.Plugin();

        var result = await plugin.DeliverAsync(Staff(), CancellationToken.None);
        await plugin.DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(FailureReasons.OutcomeUnknown, result.Reason);
        Assert.Equal(1, harness.Server.Count(HttpMethod.Post, DiscordSamples.WebhookPath));
    }

    /// <summary>A client message is skipped: a channel is read by staff, never by one client.</summary>
    [Fact]
    public async Task Deliver_ClientMessage_IsSkipped()
    {
        var harness = new PluginHarness();
        var message = NotificationMessage.Create(
            "evt-client-1", NotificationEventKinds.InvoicePaid, NotificationAudience.Client, "en", "Your invoice INV-1042 was paid.", "INV-1042", null, null, null, DateTimeOffset.UnixEpoch);

        var result = await harness.Plugin().DeliverAsync(message, CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.Skipped, result.Outcome);
        Assert.Equal(FailureReasons.AudienceNotSupported, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A missing or foreign webhook address posts nothing and answers a retry.</summary>
    /// <param name="address">The configured address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("https://evil.example.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("http://discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    public async Task Deliver_NotConfigured_PostsNothing(string? address)
    {
        var harness = new PluginHarness().With("webhook_url", address);

        var result = await harness.Plugin().DeliverAsync(Staff(), CancellationToken.None);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(FailureReasons.NotConfigured, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A text that holds the webhook address or token, or a card number, is posted without them, and no log line holds
    /// the token.
    /// </summary>
    [Fact]
    public async Task Deliver_TextWithSecrets_PostsAndLogsNoSecret()
    {
        var harness = new PluginHarness();
        harness.Server.Reply(HttpMethod.Post, DiscordSamples.WebhookPath, HttpStatusCode.OK, DiscordSamples.MessagePosted);
        var text = "Leak " + DiscordSamples.WebhookUrl + " and card 4111 1111 1111 1111";

        await harness.Plugin().DeliverAsync(Staff(text: text), CancellationToken.None);

        using var body = BodyOf(Assert.Single(harness.Server.Requests));
        var content = body.RootElement.GetProperty("content").GetString()!;
        Assert.DoesNotContain(DiscordSamples.WebhookToken, content, StringComparison.Ordinal);
        Assert.DoesNotContain("4111 1111 1111 1111", content, StringComparison.Ordinal);
        Assert.Contains(MessageSafety.Redacted, content, StringComparison.Ordinal);
        Assert.DoesNotContain(DiscordSamples.WebhookToken, harness.Logger.AllText, StringComparison.Ordinal);
    }
}
