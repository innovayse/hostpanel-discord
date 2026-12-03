using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Dtos;

/// <summary>
/// The allowed mentions object of a message. An empty <c>parse</c> list and no explicit users or roles suppress every
/// mention: <c>@everyone</c>, <c>@here</c>, a role or a user written in a client's name shows as text and pings nobody.
/// </summary>
internal sealed class DiscordAllowedMentionsWire
{
    /// <summary>Gets or sets the mention types parsed from the content; always empty.</summary>
    [JsonPropertyName("parse")]
    public IReadOnlyList<string> Parse { get; set; } = [];
}
