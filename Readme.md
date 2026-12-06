<p align="center">
  <img src="screenshots/logo.png" width="125" alt="Home Page">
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
so high scores are red and low scores are green. Community ratings are
normal review scores, so high is good and shown in green.

Hovering a badge shows the Woke Score, and Jellyfin ratings. 
Titles with no score data show `N/A` when you enable the unscored
badge.

<p align="center">
  <img src="screenshots/jellyfin1.png" width="600" alt="Home Page">
</p>

### Woke description (webviewer only)

On an item's detail page, the plugin can place a short summary above
the standard overview. It is a plain-language verdict on the title's woke
content, so you get the gist without opening anything else.

<p align="center">
  <img src="screenshots/jellyfin2.png" width="600" alt="Home Page">
</p>

### Badges on native clients

This plugin works by burning the badge directly into the image server-side, 
ensuring it is displayed correctly across all clients, 
including Android TV, Roku, and other native apps.:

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
3. Pick a plan at <https://wokejelly.nekostash.com/pricing>. 
4. Open <https://wokejelly.nekostash.com/dashboard/api-keys>, name the key (for
   example "Living room Jellyfin") and click **Create key**.
5. Copy the key right away — it starts with `jwk_live_` and is shown only once.

Each key is bound to one Jellyfin server. If you run several servers, create a
separate key for each of them.

## Installation

### Install from a Jellyfin repository (recommended)

1. Open the Jellyfin Dashboard and go to **Plugins → Repositories**.
2. Click the **+** button to add a new repository.
3. Enter a name (for example `WokeJellyfinPro`).
4. Paste the repository URL:

   ```
   https://raw.githubusercontent.com/agunawaneko/wokejellyfin/main/manifest.json
   ```

   Use the `raw.githubusercontent.com` URL above. The `github.com/.../blob/...`
   page URL does **not** work because it returns HTML instead of the manifest JSON.
5. Click **Save**, then open the **Catalog** tab and refresh.
6. Find **WokeJellyfinPro**, install it, and restart Jellyfin.
7. Open **Dashboard → Plugins → WokeJellyfinPro**, paste your `jwk_live_...` key
   into **Subscription API key**, then click **Save and activate**.

### Manual installation

1. Copy `Jellyfin.Plugin.WokeJellyfinPro.dll`,`logo.png` and `meta.json` into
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

### Trial API key

A self-service, one-time **Basic** trial API key is available to any signed-in
user, so a Jellyfin server can be evaluated before purchasing a subscription.

- **How to request:** open the dashboard **API Keys** page (`/dashboard/api-keys`)
  and click **Generate trial key** (or an admin can create one for a user from
  `/admin/trials`). Each user account may generate a trial key only once; the
  key is counted even if it is later revoked, so deleting and recreating a key
  does not reset eligibility (`TRIAL_KEY_ALREADY_EXISTS`).
- **Entitlement:** the trial grants the **Trial** plan for **14 days**. The
  14-day window starts on the key's **first use** (server registration / first
  API call), not at generation time; until then the key shows "14 days on first
  use". Admins may extend an active or expired trial by additional days from
  `/admin/trials`.
- **Usage limit:** every trial key is capped at **50 API requests** for its
  trial billing period.
- **Lifecycle:** when the 14 days (or any admin extension) elapse, the
  entitlement becomes `EXPIRED` and further requests are rejected.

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
