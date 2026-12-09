# MediaLens 1.0.3 — Release Notes

Bug fix release for duplicated poster badges.

## What's new

- Fixed the duplicate Woke Score badge on library cards. When the plugin burns the badge into the poster image, the badge drawn by the web client now hides. Before, both badges showed, one behind the other.
- The plugin settings page now says that the card badge size is not used while the badge is burned into images.

## 1.0.2 — Release Notes

Update release adding trial license support.

## What's new

- Addition of trial license: the plugin settings page now explains the free one-time Basic trial API key (14 days from first use, 50 requests, one per account and per Jellyfin server).
- Documentation updates for trial availability, entitlement and limitations (README).

## 1.0.0 — Release Notes

Initial release of the subscription-backed Woke Score plugin for Jellyfin 10.11.x.

## What's included

- Woke Score badges on library cards, item detail pages and the video player.
- Score breakdown format `w[woke]/i[critic]/c[community]`, one pill per rating.
- Burned-in poster overlays (primary and thumbnail on by default, backdrop off).
- Subscription activation with a generated server ID and device secret.
- API key validation, quota and rate-limit handling.
- "Also show community ratings" setting and 1 rem default card badge size.
- Plugin settings page with account, plan and API key instructions.

## Requirements

- Jellyfin 10.11.x
- .NET 9 runtime (provided by Jellyfin)
- A MediaLens account and API key from https://medialens.nekostash.com

## Credits

- Built with reference to [Atilil/jellytag](https://github.com/Atilil/jellytag).
- Score data from [wokeornot.org](https://www.wokeornot.org/) and [wokeometer.app](https://wokeometer.app/).
