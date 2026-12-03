namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Support;

/// <summary>
/// A synthetic webhook and the reply bodies of Discord's developer documentation (the Webhook resource, the Message
/// resource, the rate limit and the JSON error pages), with the sample identifiers of the documentation. No value here
/// belongs to a real webhook.
/// </summary>
internal static class DiscordSamples
{
    /// <summary>The webhook id of the documentation sample.</summary>
    public const string WebhookId = "223704706495545344";

    /// <summary>A synthetic webhook token, long enough to be looked for in every message and log.</summary>
    public const string WebhookToken = "Syn7heticWebhookTokenForTestsOnly_0123456789-abcdefghijklmnopqrstuvwxyzABCDEFGH";

    /// <summary>The webhook address as Discord shows it when the webhook is created.</summary>
    public const string WebhookUrl = "https://discord.com/api/webhooks/" + WebhookId + "/" + WebhookToken;

    /// <summary>The path every call to the webhook is sent to.</summary>
    public const string WebhookPath = "/api/v10/webhooks/" + WebhookId + "/" + WebhookToken;

    /// <summary>The message id of the documentation sample.</summary>
    public const string MessageId = "334385199974967042";

    /// <summary>The admin panel address of the invoice the sample messages are about.</summary>
    public const string InvoiceAdminUrl = "https://panel.example.com/admin/invoices/1042";

    /// <summary>
    /// The 200 answer to <c>POST /webhooks/{id}/{token}?wait=true</c>: a message object, members as in the Message
    /// resource reference.
    /// </summary>
    public const string MessagePosted = """
        {
          "id": "334385199974967042",
          "type": 0,
          "content": "New invoice",
          "channel_id": "290926798999357250",
          "author": {
            "bot": true,
            "id": "223704706495545344",
            "username": "Hostpanel",
            "avatar": null,
            "discriminator": "0000"
          },
          "attachments": [],
          "embeds": [],
          "mentions": [],
          "mention_roles": [],
          "pinned": false,
          "mention_everyone": false,
          "tts": false,
          "timestamp": "2017-07-11T17:27:07.299000+00:00",
          "edited_timestamp": null,
          "flags": 4,
          "components": [],
          "webhook_id": "223704706495545344"
        }
        """;

    /// <summary>The 200 answer to <c>GET /webhooks/{id}/{token}</c>, as in the Webhook resource reference; it carries the token.</summary>
    public const string Webhook = """
        {
          "name": "test webhook",
          "type": 1,
          "channel_id": "199737254929760256",
          "token": "Syn7heticWebhookTokenForTestsOnly_0123456789-abcdefghijklmnopqrstuvwxyzABCDEFGH",
          "avatar": null,
          "guild_id": "199737254929760256",
          "id": "223704706495545344",
          "application_id": null
        }
        """;

    /// <summary>The 429 answer of the rate limit page, with the wait in seconds.</summary>
    /// <param name="seconds">The <c>retry_after</c> value, as Discord writes it.</param>
    /// <returns>The body.</returns>
    public static string RateLimited(string seconds)
    {
        return "{ \"message\": \"You are being rate limited.\", \"retry_after\": " + seconds + ", \"global\": false }";
    }

    /// <summary>The 404 answer for a deleted webhook, JSON error code 10015 (Unknown Webhook).</summary>
    public const string UnknownWebhook = """
        {
          "message": "Unknown Webhook",
          "code": 10015
        }
        """;

    /// <summary>The 400 answer for an invalid body, JSON error code 50035, as in the JSON error codes reference.</summary>
    public const string InvalidFormBody = """
        {
          "code": 50035,
          "errors": {
            "content": {
              "_errors": [
                {
                  "code": "BASE_TYPE_MAX_LENGTH",
                  "message": "Must be 2000 or fewer in length."
                }
              ]
            }
          },
          "message": "Invalid Form Body"
        }
        """;

    /// <summary>A 500 answer; Discord documents no body for it, so it is an empty JSON object.</summary>
    public const string ServerError = "{}";
}
