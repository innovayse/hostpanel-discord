namespace Innovayse.Hostpanel.Plugins.Discord.Domain;

/// <summary>A message Discord posted.</summary>
/// <param name="Id">The message id Discord gave it, a snowflake.</param>
public sealed record SentMessage(string Id);
