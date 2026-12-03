# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-02

### Added

- Discord notification channel (`discord`, type `App`) built on `Hostpanel.Sdk` 3.19.0 and the SDK notification channel
  contract (`INotificationChannelPlugin`, capability `notificationChannel`); minimum host 0.12.0.
- Staff messages for the events the operator routes to the channel in the admin panel (a new order, a paid invoice, a
  new ticket, a failed provisioning, ...), posted through a channel webhook and rendered from a template with `{text}`,
  `{number}` and `{link}` (the admin panel link). Client messages are skipped (`audience_not_supported`).
- Each event is posted once per webhook, keyed by the event id in the plugin store. A 429 or 503 is retried briefly with
  a back off that honours Discord's `retry_after`; a longer wait is answered to the host as a retry carrying it. A post
  whose outcome is unknown is never repeated. A failed message never throws at the operation that raised the event.
- `POST /test` (admin) posts a real test message; Test Connection reads the webhook without posting anything.
- The webhook URL is a secret setting, accepted only as an https `discord.com` or `discordapp.com` webhook address,
  never logged or returned; every post suppresses mentions and link previews, and messages never carry the webhook
  token or a card number.
