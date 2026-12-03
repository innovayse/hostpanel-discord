namespace Innovayse.Hostpanel.Plugins.Discord.Domain;

/// <summary>
/// The rules of the name a message is posted under, which overrides the webhook's own name. Discord limits the name to
/// 1 to 80 characters and refuses a name that holds <c>discord</c> or <c>clyde</c> in any case.
/// </summary>
public static class WebhookUsername
{
    /// <summary>The longest name Discord accepts.</summary>
    public const int MaxLength = 80;

    /// <summary>The words Discord refuses in a webhook name, compared without case.</summary>
    private static readonly string[] ForbiddenWords = ["discord", "clyde"];

    /// <summary>Tells whether a name is one Discord accepts.</summary>
    /// <param name="name">The name, already trimmed.</param>
    /// <returns><see langword="true"/> for an accepted name.</returns>
    public static bool IsValid(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return name.Length is > 0 and <= MaxLength
            && !name.Any(char.IsControl)
            && !ForbiddenWords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));
    }
}
