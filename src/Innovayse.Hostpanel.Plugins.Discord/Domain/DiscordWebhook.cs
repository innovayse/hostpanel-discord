using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Discord.Domain;

/// <summary>
/// A Discord channel webhook, read from the address Discord shows when the webhook is created
/// (<c>https://discord.com/api/webhooks/{id}/{token}</c>). Only an https address on <c>discord.com</c> or
/// <c>discordapp.com</c> on the default port, without user info, query or fragment, is accepted. The token is a secret:
/// this is a class and not a record, and <see cref="ToString"/> names only the webhook id, so no generated member can
/// ever print it.
/// </summary>
public sealed class DiscordWebhook
{
    /// <summary>The hosts a webhook address may name; every call goes to the first one.</summary>
    public static readonly IReadOnlyList<string> AllowedHosts = ["discord.com", "discordapp.com"];

    /// <summary>The path of a webhook, optionally with an API version segment.</summary>
    private static readonly Regex WebhookPath = new(
        @"^/api(?:/v[0-9]{1,2})?/webhooks/(?<id>[0-9]{17,20})/(?<token>[A-Za-z0-9_-]{20,128})/?$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    /// <summary>Initializes a new instance of the <see cref="DiscordWebhook"/> class.</summary>
    /// <param name="id">The webhook id, a snowflake.</param>
    /// <param name="token">The webhook token.</param>
    private DiscordWebhook(string id, string token)
    {
        Id = id;
        Token = token;
    }

    /// <summary>Gets the webhook id, a snowflake; not a secret.</summary>
    public string Id { get; }

    /// <summary>Gets the webhook token. Never logged, never returned.</summary>
    public string Token { get; }

    /// <summary>Reads a webhook address.</summary>
    /// <param name="text">The address as the operator pasted it.</param>
    /// <param name="webhook">The webhook, or <see langword="null"/> when the address is not accepted.</param>
    /// <returns><see langword="true"/> when the address is a Discord webhook address.</returns>
    public static bool TryParse(string? text, out DiscordWebhook? webhook)
    {
        webhook = null;
        if (string.IsNullOrWhiteSpace(text) || !Uri.TryCreate(text.Trim(), UriKind.Absolute, out var url))
        {
            return false;
        }

        if (url.Scheme != Uri.UriSchemeHttps
            || !url.IsDefaultPort
            || url.UserInfo.Length > 0
            || url.Query.Length > 0
            || url.Fragment.Length > 0
            || !AllowedHosts.Contains(url.IdnHost.ToLowerInvariant()))
        {
            return false;
        }

        var match = WebhookPath.Match(url.AbsolutePath);
        if (!match.Success)
        {
            return false;
        }

        webhook = new DiscordWebhook(match.Groups["id"].Value, match.Groups["token"].Value);
        return true;
    }

    /// <summary>Names the webhook by its id only; the token is never part of the text.</summary>
    /// <returns>The text, for example <c>webhook 223704706495545344</c>.</returns>
    public override string ToString()
    {
        return "webhook " + Id;
    }
}
