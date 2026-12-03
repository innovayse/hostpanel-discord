using Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Infrastructure;

/// <summary>Reading the settings: a bad value is named, never shown.</summary>
public sealed class DiscordSettingsReaderTests
{
    /// <summary>Builds a reader over the given settings.</summary>
    /// <param name="settings">The settings by key, without the prefix.</param>
    /// <returns>The reader.</returns>
    private static DiscordSettingsReader Reader(params (string Key, string? Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>("integration:discord:" + s.Key, s.Value)))
            .Build();
        return new DiscordSettingsReader(configuration);
    }

    /// <summary>A valid webhook and name are read.</summary>
    [Fact]
    public void ReadClient_Valid_ReadsTheWebhookAndTheName()
    {
        var options = Reader((DiscordConfigKeys.WebhookUrl, " " + DiscordSamples.WebhookUrl + " "), (DiscordConfigKeys.Username, "Alerts")).ReadClient();

        Assert.Equal(DiscordSamples.WebhookId, options.Webhook.Id);
        Assert.Equal("Alerts", options.Username);
    }

    /// <summary>A foreign address is refused and the failure never holds the address.</summary>
    [Fact]
    public void ReadClient_ForeignAddress_FailsWithoutTheValue()
    {
        var address = "https://evil.example/api/webhooks/" + DiscordSamples.WebhookId + "/" + DiscordSamples.WebhookToken;

        var failure = Assert.Throws<InvalidOperationException>(() => Reader((DiscordConfigKeys.WebhookUrl, address)).ReadClient());

        Assert.DoesNotContain(DiscordSamples.WebhookToken, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("evil", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A name Discord refuses is refused before any call.</summary>
    [Fact]
    public void ReadClient_RefusedName_Fails()
    {
        Assert.Throws<InvalidOperationException>(
            () => Reader((DiscordConfigKeys.WebhookUrl, DiscordSamples.WebhookUrl), (DiscordConfigKeys.Username, "discord")).ReadClient());
    }

    /// <summary>A blank template reads as none.</summary>
    [Fact]
    public void ReadNotifications_BlankTemplate_IsNull()
    {
        Assert.Null(Reader((DiscordConfigKeys.MessageTemplate, "  ")).ReadNotifications().Template);
    }
}
