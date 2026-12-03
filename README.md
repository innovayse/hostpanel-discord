# Hostpanel Discord plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Operator guide](docs/operator-guide.md)

A Discord notification channel for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse.
It implements the SDK's optional notification channel contract (`INotificationChannelPlugin`, capability
`notificationChannel`): the host decides which business events (a new order, a paid invoice, a ticket, a failed
provisioning, a contact form message, ...) go to the channel, writes each message to its own outbox and delivers it from a
background queue; the plugin posts the staff message to a Discord channel through a channel webhook. It is an external
plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package and is never added to
the host.

- Plugin id: `discord`, type `App`, manifest version 2, capabilities `endpoints` and `notificationChannel`.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`, the first release with
  `INotificationChannelPlugin`. Minimum host 0.12.0.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Operation | Discord API | Notes |
|---|---|---|
| Deliver a message (`DeliverAsync`) | `POST /api/v10/webhooks/{id}/{token}?wait=true` ([Execute Webhook](https://discord.com/developers/docs/resources/webhook#execute-webhook)) | JSON body `content`, `username` when set, `allowed_mentions: {"parse": []}` and `flags: 4` (`SUPPRESS_EMBEDS`). `wait=true` makes Discord answer with the posted message, so a success is a confirmed post. Staff messages only; once per event id and webhook. |
| Test message (`POST /test`, admin) | same | Posts a fixed test text to the configured channel. The request body is ignored, so the route cannot post anywhere else. |
| Test Connection | `GET /api/v10/webhooks/{id}/{token}` ([Get Webhook with Token](https://discord.com/developers/docs/resources/webhook#get-webhook-with-token)) | Reads the webhook; posts nothing. |

The content is the operator's template, rendered with `{text}` (the host's message), `{number}` (the record number) and
`{link}` (the admin panel link). The default is `{text} {link}`. An event kind the plugin does not know is still posted,
from `{text}`. The content is cut to Discord's 2000 characters.

What the host is answered:

| Situation | Answer |
|---|---|
| The message was posted, now or by an earlier delivery of the same event id | `Delivered` |
| Discord answered 429 or 503 and the short in-call back off (1 s, 2 s; only when Discord asks for 5 s or less) did not help, or another delivery holds the event, or the plugin is not configured | `RetryLater`, with Discord's wait (`retry_after` from the 429 body, else the `Retry-After` header) or `null` (the host's back off) |
| Discord refused the message (4xx other than 429, for example `10015` Unknown Webhook or `50035` Invalid Form Body), or the outcome is unknown (timeout, dropped connection, 5xx other than 503) | `Failed`, reason `discord_<code>`, `refused`, `outcome_unknown` or `unreadable_answer`; never posted again |
| A client message | `Skipped`, reason `audience_not_supported`: a Discord channel is read by staff, never by one client |

Discord's webhook API has no idempotency key, so the plugin keeps a marker per event id and webhook id in the plugin
store. A posted or failed event is never posted again; a redelivery answers `Delivered` for a message already posted.
Reasons are short codes, never Discord's text or the webhook address.

## Security

- The webhook URL holds the webhook token, which is the only credential: it is a `secret` setting (stored encrypted by
  the host), never logged, never returned, and removed from any message that would repeat it. `DiscordWebhook` and
  `DiscordClientOptions` are classes whose text names only the webhook id. The host's HTTP client for plugins writes no
  request log and follows no redirect.
- Only `https://discord.com/...` or `https://discordapp.com/...` on the default port, with the path
  `/api[/vN]/webhooks/{id}/{token}` and no user info, query or fragment, is accepted. Every call goes to
  `https://discord.com/api/v10/`, and the final host of every answer is checked.
- Every post suppresses mentions (`allowed_mentions.parse` empty, no `users` or `roles`), so `@everyone`, `@here`, a role
  or a user id in a client's name shows as text and pings nobody.
- Every post sets `SUPPRESS_EMBEDS`, so Discord does not fetch the admin panel link to build a preview.
- A card number (13 to 19 digits passing the Luhn check) is replaced before posting.

## Assumptions to verify

These are taken from Discord's developer documentation or are reasonable readings of it, but were not checked against a
live webhook:

1. Webhook execution is rate limited per webhook (commonly observed as about 5 requests per 2 seconds and 30 messages
   per minute per channel); the documentation publishes no fixed numbers, so the plugin relies only on 429 and
   `retry_after`, never on a local quota.
2. A 429 body's `retry_after` is in seconds with a fraction (API v10), and a 429 from the Cloudflare layer may come
   without a JSON body, in which case the `Retry-After` header is used.
3. A 503 means the request was not processed and can be retried; any other 5xx may have posted the message and is
   never retried.
4. The `username` override follows the webhook name rules: 1 to 80 characters, and a name containing `discord` or
   `clyde` is refused (documented for creating a webhook; assumed to apply to the override).
5. `discordapp.com` webhook addresses keep working and address the same webhook as `discord.com`; `canary.` and `ptb.`
   hosts are refused on purpose.
6. A webhook token is 20 to 128 characters of `A-Z a-z 0-9 _ -`, and a webhook id is a 17 to 20 digit snowflake.
7. `flags: 4` (`SUPPRESS_EMBEDS`) is accepted on Execute Webhook, as the documentation lists it among the flags a
   webhook message may set.
8. Discord asks API clients for a `User-Agent` of the form `DiscordBot ($url, $versionNumber)`; the plugin sends one.

## Marketplace listing

The cover and three screenshots are in `screenshots/` (1600 by 1000, WebP) and ship in the package; their editable SVG
sources are in `design/`. They are mockups of this plugin's own Hostpanel settings and message flow. Only generic example
data is shown.

## Brand assets

The plugin icon, the cover and the screenshots show the official Discord logo, unaltered, as Discord publishes it for the
press and partners on its own brand page (`https://discord.com/branding`; the file is
`https://cdn.discordapp.com/assets/content/a736b95923ddbc155e828651c92471292e40727655d770a06cec89c48ba0b41f.zip`). The icon is that file with only `role="img"` and a `<title>` added to the root. The
design sources in `design/` use its path data and colors character for character inside a group whose `transform` only
sets position and size, and the cover and the screenshots are rendered from them at 1600 by 1000. `BrandAssetsTests` pins
the path data and the colors. The Discord name and logo belong to their owner and are used here only to identify the
service this plugin connects to; they are not licensed under this repository's license.

## Layout

See [rules/plugin.md](rules/plugin.md). `src/` holds the plugin in `Domain/`, `Application/` and `Infrastructure/`;
`tests/` mirrors it, with `StubHttpServer` answering the reply bodies of Discord's developer documentation.

## Building and releasing

Build and test in a container (see [rules/testing.md](rules/testing.md)). CI (`.github/workflows/ci.yml`) builds with
warnings as errors, runs the tests and stages the package. A version tag `vX.Y.Z` runs `release.yml`, which signs the
package in the protected `release` environment and uploads it to the marketplace (see
[rules/plugin.md](rules/plugin.md#signing-and-release)).
