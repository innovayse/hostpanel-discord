using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Discord.Domain;

/// <summary>
/// The plugin store keys of a delivery. A key names an event and a webhook by a hash, so it fits the store's key rules
/// whatever the event id, and moving the channel to another webhook sends the event there once more.
/// </summary>
public static class DeliveryKeys
{
    /// <summary>How many hex characters of the hash a key keeps (160 bits).</summary>
    private const int HashLength = 40;

    /// <summary>Gives the key that marks an event as settled on a webhook: sent, or failed for good.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="webhookId">The webhook id.</param>
    /// <returns>The key.</returns>
    public static string Done(string eventId, string webhookId)
    {
        return "done:" + Hash(eventId, webhookId);
    }

    /// <summary>Gives the key a delivery holds while it posts an event to a webhook.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="webhookId">The webhook id.</param>
    /// <returns>The key.</returns>
    public static string Lock(string eventId, string webhookId)
    {
        return "lock:" + Hash(eventId, webhookId);
    }

    /// <summary>Hashes an event id and a webhook id together.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="webhookId">The webhook id.</param>
    /// <returns>The first <see cref="HashLength"/> lower case hex characters of the SHA-256.</returns>
    private static string Hash(string eventId, string webhookId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(eventId + "\n" + webhookId));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..HashLength];
    }
}
