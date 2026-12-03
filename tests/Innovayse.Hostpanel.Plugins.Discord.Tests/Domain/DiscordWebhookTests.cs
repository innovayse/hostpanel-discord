using Innovayse.Hostpanel.Plugins.Discord.Domain;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Domain;

/// <summary>Reading a webhook address: only an https Discord webhook address is accepted, and its text never shows the token.</summary>
public sealed class DiscordWebhookTests
{
    /// <summary>The address forms Discord gives are accepted, and the id and token are read.</summary>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData(DiscordSamples.WebhookUrl)]
    [InlineData("https://discordapp.com/api/webhooks/" + DiscordSamples.WebhookId + "/" + DiscordSamples.WebhookToken)]
    [InlineData("https://discord.com/api/v10/webhooks/" + DiscordSamples.WebhookId + "/" + DiscordSamples.WebhookToken)]
    [InlineData("https://DISCORD.com/api/webhooks/" + DiscordSamples.WebhookId + "/" + DiscordSamples.WebhookToken + "/")]
    public void TryParse_DiscordAddress_IsAccepted(string address)
    {
        Assert.True(DiscordWebhook.TryParse(address, out var webhook));
        Assert.Equal(DiscordSamples.WebhookId, webhook!.Id);
        Assert.Equal(DiscordSamples.WebhookToken, webhook.Token);
    }

    /// <summary>Any other scheme, host, port, user info, query, fragment or path is refused.</summary>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not an address")]
    [InlineData("http://discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://discord.com.evil.example/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://evil.example/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://canary.discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://discord.com:8443/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://user:pass@discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly?thread_id=1")]
    [InlineData("https://discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly#x")]
    [InlineData("https://discord.com/api/webhooks/223704706495545344/Syn7heticWebhookTokenForTestsOnly/slack")]
    [InlineData("https://discord.com/api/webhooks/abc/Syn7heticWebhookTokenForTestsOnly")]
    [InlineData("https://discord.com/api/webhooks/223704706495545344/short")]
    [InlineData("https://discord.com/api/webhooks/223704706495545344/../../users/@me")]
    public void TryParse_OtherAddress_IsRefused(string? address)
    {
        Assert.False(DiscordWebhook.TryParse(address, out var webhook));
        Assert.Null(webhook);
    }

    /// <summary>The text of a webhook names the id only.</summary>
    [Fact]
    public void ToString_NeverHoldsTheToken()
    {
        DiscordWebhook.TryParse(DiscordSamples.WebhookUrl, out var webhook);

        Assert.Equal("webhook " + DiscordSamples.WebhookId, webhook!.ToString());
    }
}
