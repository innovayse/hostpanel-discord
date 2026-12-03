using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Discord.Infrastructure.Dtos;

/// <summary>The message object Discord answers an executed webhook with when <c>wait=true</c>; only the id is read.</summary>
internal sealed class DiscordMessageWire
{
    /// <summary>Gets or sets the message id, a snowflake sent as a string.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}
