<p align="center">
  <img src="screenshots/logo.jpg" width="512" alt="Home Page">
</p>

# WokeJellyfinPro

WokeJellyfinPro adds **Woke Scores** to your Jellyfin library. It shows how much
"woke" content a movie or show contains, next to the scores you already know
(Jellyfin community rating), so you can decide what to watch before
you press play.

It works inside the normal Jellyfin web interface and on native clients, and it
needs a WokeJellyfinPro subscription and API key.

## What it shows

### Score badges

A compact pill badge appears in the top-left corner of library posters, at the
top of item detail pages, and in the video player. Each rating gets its own
pill with its own colour:

| Pill | Meaning | Colour |
| --- | --- | --- |
| `w6` | Woke Score, 0–10 | Green below 4, amber 4–6.9, red 7 and above |
| `c7` | Jellyfin community rating | Green 7 and above, red below 7 |

The Woke Score uses its own scale: a **higher** number means more woke content,
so high scores are red and low scores are green. IMDb and community ratings are
normal review scores, so high is good and shown in green.

Hovering a badge shows the title, the Woke Score, and the IMDb and Jellyfin
ratings. Titles with no score data show `N/A` when you enable the unscored
badge.

<p align="center">
  <img src="screenshots/jellyfin1.png" width="600" alt="Home Page">
</p>

### Wokeometer description

On an item's detail page, the plugin can place a short summary above
the standard overview. It is a plain-language verdict on the title's woke
content, so you get the gist without opening anything else.

<p align="center">
  <img src="screenshots/jellyfin2.png" width="600" alt="Home Page">
</p>

### Badges on native clients

Android TV, Roku, Swiftfin, Kodi and other native clients do not run the Jellyfin
web interface, so they cannot display injected badges. For those clients the
plugin can **burn the badge into the image itself**, server-side:

- Primary (poster) images — on by default
- Thumbnail images — on by default
- Backdrop images — off by default

Only images you enable are touched; backdrops stay untouched unless you turn them
on. Every generated overlay is cached on the server, so the extra work happens
once per image.

## Where the scores come from

Scores are fetched from the WokeJellyfinPro service and cached on your Jellyfin
server. Nothing is scraped or generated on your machine, and no library metadata
is modified. The optional burned-in overlays only change the image bytes that
Jellyfin serves for that request.

## Requirements

- Jellyfin 10.11.x
- A WokeJellyfinPro account with an active plan
- One API key per Jellyfin server

## Getting an API key

1. Create an account at <https://wokejelly.nekostash.com/register> (email and
   password).
2. Enter the 6-digit code sent to your email to verify the account.
3. Pick a plan at <https://wokejelly.nekostash.com/pricing>. The free plan is
   enough to start; paid plans add monthly requests and Jellyfin servers.
4. Open <https://wokejelly.nekostash.com/dashboard/api-keys>, name the key (for
   example "Living room Jellyfin") and click **Create key**.
5. Copy the key right away — it starts with `jwk_live_` and is shown only once.

Each key is bound to one Jellyfin server. If you run several servers, create a
separate key for each of them.

## Installation

1. Copy `Jellyfin.Plugin.WokeJellyfinPro.dll` into
   `<jellyfin-config>/plugins/WokeJellyfinPro/`.
2. Restart Jellyfin.
3. Open **Dashboard → Plugins → WokeJellyfinPro**.
4. Paste your `jwk_live_...` key into **Subscription API key**.
5. Click **Save and activate**.

After activation the plugin reports the plan, the server limit and the last
validation time. **Check subscription** re-validates at any time without saving.

## Settings

**Subscription**

- Subscription API key, connection status and the registered server ID
- Save and activate / Check subscription

**Display**

- Badges on library poster cards
- Wokeometer description above the overview
- Burn the badge into poster images (native clients)
- Overlay primary images, overlay thumbnails, overlay backdrops
- Show a badge for unscored titles
- Also show community ratings
- Library card badge size (rem)

**Caching and diagnostics**

- Score cache duration, subscription cache duration, request timeout
- Diagnostic logging (status codes and error codes only, never credentials)

## Your data

The API key and the device credentials stay on the Jellyfin server. They are
never sent to the browser, exposed in the plugin settings page (the key field is
always blank), or written to normal logs. Only the score requests made by the
plugin leave your server, and they carry your key, a server identifier and a
device proof.

## Status messages

The plugin settings page shows a clear reason whenever scores cannot be loaded:

| Status | Meaning |
| --- | --- |
| `unconfigured` | No API key saved yet |
| `invalid_key` | The key was revoked or is wrong |
| `subscription_required` | The account has no active plan |
| `subscription_expired` | The paid period ended |
| `server_not_registered` | The server activation was reset |
| `server_limit` | The plan's server limit is reached |
| `server_auth_failed` | Device credentials no longer match |
| `quota_exceeded` | The monthly request quota is used up |
| `api_unavailable` | The score service is unreachable; Jellyfin keeps working |

Use **Check subscription** to retry validation after fixing an issue, and see
<https://wokejelly.nekostash.com/dashboard> for your plan, servers and usage.

## Credits

Built with reference to [Atilil/jellytag](https://github.com/Atilil/jellytag).
Score data is sourced from [wokeornot.org](https://www.wokeornot.org/) and [wokeometer.app](https://wokeometer.app/).
