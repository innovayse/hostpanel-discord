# Discord notifications: operator guide

This page explains how to create the Discord webhook the plugin needs, how to configure it, and how to choose which
events it posts.

## 1. Create the webhook in Discord

You need the **Manage Webhooks** permission on the channel.

1. In Discord, open the server, then **Edit Channel** (the gear next to the channel that should receive the messages).
2. Open **Integrations**, then **Webhooks**, then **New Webhook**.
3. Give the webhook a name and, if you like, an avatar. Messages are posted under this name unless you set another one
   in the plugin.
4. Click **Copy Webhook URL**. It looks like `https://discord.com/api/webhooks/123456789012345678/AbC...`.

The URL is a password: anyone who has it can post to the channel. Never paste it anywhere else. If it leaks, delete the
webhook in Discord (the old URL stops working at once), create a new one and paste the new URL into the plugin.

Use a channel that only staff can read: the messages hold order, invoice and ticket numbers and links into the admin
panel.

## 2. Configure the plugin

Open **Integrations**, then **Discord**, in the admin panel.

| Setting | Required | What to enter |
|---|---|---|
| Webhook URL | yes | The URL from step 1. Only an `https://discord.com/api/webhooks/...` or `https://discordapp.com/api/webhooks/...` address is accepted. It is stored encrypted, never shown again and never written to a log. |
| Posted as | no | The name messages are posted under, up to 80 characters. Discord refuses a name that holds "discord" or "clyde". Blank uses the webhook's own name. |
| Message | no | The template of a message. Default: `{text} {link}`. |

A template knows three tokens: `{text}` (the message the panel wrote for the event), `{number}` (the order, invoice or
ticket number) and `{link}` (the admin panel link). Nothing else from the order, invoice or ticket can reach a message,
and the plugin removes the webhook URL or anything that looks like a card number from a message before it is posted. A
message is cut to 2,000 characters, the most Discord accepts. Discord markdown in a template works as usual.

Mentions are always turned off: `@everyone`, `@here`, a role or a user written in a message, for example in a client's
name, shows as text and notifies nobody. Link previews are off too, so Discord never opens your admin panel link.

## Choose the events

The plugin does not decide which events it posts. In the host admin panel, open the notification channels page, pick
**Discord** and choose the staff events it gets: a new order, a paid invoice, an overdue invoice, a new ticket or a
ticket reply, a suspended service, a failed provisioning, a failed domain registration, a contact form message, and the
channel test. Client events are not posted: a Discord channel is read by staff, never by one client, so a client message
routed to this channel is skipped.

## 3. Test it

- **Test Connection** on the Integrations page reads the webhook from Discord. It posts nothing. A deleted webhook or a
  wrong URL shows as unavailable; a rate limit as degraded.
- **Post a test message** with an admin call to the plugin's `POST /test` route. It posts a fixed text to the configured
  channel.

## Delivery rules

- **Once per event.** Each event is posted at most once to a webhook: when the host delivers the same message again (it
  does, until it is settled), nothing is posted twice. If you change the webhook URL to another webhook, events that are
  still being delivered go to the new one.
- **Rate limits.** When Discord answers 429 (too many requests) or 503, the plugin waits a few seconds at most (1, then
  2 seconds, or as long as Discord asks in `retry_after` when that is 5 seconds or less) and tries again, up to three
  times. If Discord is still busy, or asks for a longer wait, the plugin tells the host to retry after Discord's wait;
  the host schedules the next delivery and counts the attempts. The plugin never holds the call for a long wait.
- **Refused.** When Discord refuses a message for good (for example error 10015, the webhook was deleted), the message is
  marked failed in the host with the reason `discord_<error code>` and is not retried.
- **Unknown outcome.** When Discord answers with a server error or the connection drops, Discord may already have posted
  the message, so it is marked failed with the reason `outcome_unknown` and not posted again.
- **Never blocking.** A slow or failed message never stops the order, payment, ticket or provisioning that raised the
  event: the host delivers from its own queue.
- **Privacy.** The webhook URL and message texts never appear in a log, an error, a reason or a response.
