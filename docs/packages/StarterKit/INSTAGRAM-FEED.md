# Instagram Feed (0.100)

Authorized Instagram Business/Creator feed for the Starter Kit: Block Grid component, encrypted tokens,
server-side sync, and plan entitlement gating.

## Feature overview

Editors connect an Instagram Business or Creator account under **Site Settings → Instagram**, then place an
**Instagram Feed** block on any page. Visitors see cached posts and Reels that link out to Instagram. No Meta SDK
loads on the public site, and access tokens never reach the browser.

## Supported account types

| Mode | Account | Notes |
| --- | --- | --- |
| Connect Instagram (OAuth) | Business or Creator | Instagram Login; scope `instagram_business_basic` |
| Manual token | Business or Creator | Long-lived Instagram User token from Meta |
| Curated URLs | Any public post URL | Editor pastes `/p/`, `/reel/` or `/tv/` links — **not** an automatic feed |

Personal accounts that are not Professional (Business/Creator) are outside the Instagram Login API surface.

## Architecture audit (reuse)

| Need | Reuse | New |
| --- | --- | --- |
| Block schema / mapper / partial | `EnsureSectionPairAsync`, Image Gallery / Video patterns | `umbfyInstagramFeed` pair + mapper |
| Layout FE | `GalleryLayout`, `umbfy-carousel.js`, masonry CSS columns | IG tile markup (permalink, Reel badge, caption) |
| Secrets | ASP.NET DataProtection (Env Manager pattern) | File store under `umbraco/Data/UMBFY.StarterKit/instagram/` |
| Sync job | `NewsletterRetryService` + `IServerRoleAccessor` | `InstagramFeedSyncHostedService` (~60 min) |
| Licensing | `UmbfyFeatureCatalog.Block(...)` | Feature key `umbfy.component.instagram-feed` |
| Safe Embed | Host allowlist / sandbox | **Not** used for the feed (no scraping; Graph API only) |
| Hub | Licence delivery | Meta OAuth is **not** Hub activation |

## Modes

1. **Manual token** — paste a long-lived Instagram User token; validate via Graph; store encrypted; refresh when eligible.
2. **Connect Instagram** — Business Login for Instagram (authorization code → short-lived → long-lived). Scope: `instagram_business_basic` only.
3. **Curated public posts** — editor pastes individual `instagram.com` / `instagr.am` post URLs + optional username for a Follow button. **Not** an automatic public feed; no scraping.

Authorized feeds sync automatically. Curated URLs never imply that a public profile’s latest posts can be fetched with an App ID alone.

## Meta API (confirmed)

Do **not** use the discontinued Instagram Basic Display API.

- Authorize: `https://www.instagram.com/oauth/authorize` with `instagram_business_basic`
- Token exchange: `POST https://api.instagram.com/oauth/access_token`
- Long-lived: `GET https://graph.instagram.com/access_token?grant_type=ig_exchange_token&client_secret=…&access_token=…`
- Refresh: `GET https://graph.instagram.com/refresh_access_token?grant_type=ig_refresh_token&access_token=…` (token ≥ 24h old, not expired; ~60 days)
- Media: `GET https://graph.instagram.com/me/media?fields=id,caption,media_type,media_url,thumbnail_url,permalink,timestamp,children{…}`

App Secret and tokens never leave the server. Never log raw tokens.

## Meta application setup

1. Create a Meta app with **Instagram** product (Instagram API with Instagram Login).
2. Add a Business or Creator Instagram account as a tester (or complete App Review for production).
3. Set the Valid OAuth Redirect URI to your site’s callback (see Configuration).
4. Copy App ID and App Secret into server configuration only.

### Required permissions

- `instagram_business_basic` — read authorized account profile and media.

No messaging, publish, or insights scopes are requested.

### Meta App Review

Production use for customers outside your Meta app roles requires App Review for `instagram_business_basic`. Until approved, only app admins/developers/testers can complete Connect Instagram. Manual long-lived tokens from Graph API Explorer remain usable for development.

## Configuration

```json
"UMBFY": {
  "StarterKit": {
    "Instagram": {
      "AppId": "",
      "AppSecret": "",
      "RedirectUri": "https://www.example.com/umbraco/umbfy/instagram/callback",
      "SyncIntervalMinutes": 60,
      "CacheRetentionHours": 72,
      "MaxMediaPerConnection": 24,
      "Storage": "Database"
    }
  }
}
```

Redirect URI must match Meta exactly. The App Secret must never appear in JavaScript, public APIs, or logs.

## Manual token setup

1. Open **Website Settings → [site] → Instagram**.
2. Choose **Use access token**, paste a long-lived token, **Validate and connect**.
3. When the website has one account, Instagram Feed blocks use it automatically: leave the block's Connection Id
   empty. With several accounts, copy the **Connection id** into the block.

## OAuth integration setup

1. Configure AppId, AppSecret, RedirectUri as above.
2. On Site Settings › Instagram, click **Connect Instagram**.
3. Complete Meta consent; the callback exchanges the code server-side, stores the long-lived token encrypted, and
   returns to Site Settings › Instagram with the result.
4. Use **Refresh feed**, **Disconnect**, or connect again to replace the token.

The OAuth `state` is signed and encrypted with Data Protection, lasts 15 minutes and is single-use. An invalid,
tampered or expired state is rejected (CSRF protection). It needs no server memory, so the callback also works after a
restart or on another server that shares the Data Protection key ring. Permission-denied and revoked/expired tokens surface as connection status with editor-facing messages; the last successful snapshot may still render within retention.

## Adding the feed to a page

1. Insert **Instagram Feed** from the Media Block Grid group.
2. Set heading / supporting text with the shared heading editor.
3. Leave **Connection Id** empty to use the website's only Instagram account, paste a Connection id when it has
   several, or paste curated post URLs (one per line).
4. Choose layout: Grid, Carousel, or Masonry.
5. Optional: Follow button, captions, Instagram icon, Reels (all on by default), Buttons under the feed, Image
   Shape (square by default), Grid Layout per device, section background / Component Design.

The block is set up like every other Starter Kit block: the shared **Heading** editor (title, tag, eyebrow) and
Buttons on the Content tab; the shared Block Chrome (Background, Spacing, Visibility), Heading/Text Style, Grid Layout
and Design & Motion on Settings. Upgrades attach these automatically; the four Show switches move to the
"on by default" toggle, keeping saved choices.

## Layout configuration

| Layout | Behaviour |
| --- | --- |
| Grid | Responsive columns (Grid Layout / Component Design) |
| Carousel | Horizontal scroll + previous/next (`umbfy-carousel.js`) |
| Masonry | CSS columns, natural heights |

Appearance (columns, gap, radius, hover, section width) uses Theme Designer tokens and Component Design — not a duplicate design system.

## Synchronization and cache

- Background sync about every **60 minutes** (configurable) on SchedulingPublisher / Single only.
- Pages never call Instagram: they render the cached or saved snapshot. Until the first sync, a feed with a Follow
  username shows the heading and the Follow button; with nothing to show at all (no posts, no curated URLs, no Follow
  link) the block is hidden on the site, like every other empty block. The "No Instagram posts" notice is only
  seen in the sample from the component catalogue API.
- Snapshots persist under `umbraco/Data/UMBFY.StarterKit/instagram/snapshots/`.
- Memory cache + stale serve during temporary API failures (default **72** hours retention).
- Disconnect / revocation deletes tokens and snapshots.
- Bounded failures are logged without taking down the public site.

## Token renewal

Long-lived tokens refresh when within ~7 days of expiry and at least 24 hours old (Meta rules). A pasted token whose
expiry is unknown is refreshed once it is a day old, which also records its expiry; failed attempts retry at most once
a day. When Meta reports the token invalid (Graph error code 190), the connection shows **Expired** (or **Revoked**) and
editors reconnect.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Connect button missing | AppId / AppSecret / RedirectUri all set |
| OAuth lands with error | Redirect URI mismatch; app roles; permission denied |
| Empty feed | Connection id wrong website; sync error; curated URLs invalid |
| Cross-site empty | Connections are Home-scoped; block on another site cannot use them |
| Stale posts | Refresh feed; wait for next sync cycle; API rate limits |

## Security considerations

- Tokens encrypted with Data Protection, in the site database; no second database.
- Website-scoped APIs; cross-site disconnect/list rejected.
- Backoffice Content section authorization on management APIs, plus content permissions on the website itself: browse
  to see its connections, update to connect, refresh or disconnect. Editors whose start node is another site get 403.
- HTTPS-only redirects and media URL host checks; captions HTML-encoded.
- HTTP timeouts; secret redaction in API error logs.
- Minimum permission: `instagram_business_basic` only.

## Storage and multi-server hosting

Connections, encrypted tokens and feed snapshots are kept in the site's own database, through Umbraco's key/value
table. No second database and no new schema: the state is backed up and restored with the site, survives a
container rebuild, and every node of a load-balanced farm reads the same values.

| `UMBFY:StarterKit:Instagram:Storage` | Where state lives | When to use it |
| --- | --- | --- |
| `Database` (default) | Site database, key/value table | Always, and required for multi-server |
| `FileSystem` | `umbraco/Data/UMBFY.StarterKit/instagram/` | A single server that must keep the pre-0.104 layout |

**Multi-server also needs a shared Data Protection key ring.** Tokens are encrypted before they are stored, so a
token written by one node can only be read by a node that shares the keys — the same requirement Umbraco already
has for every other protected payload. Without it the token reads as absent and the connection asks to be
reconnected; the log says so explicitly rather than failing silently.

Render paths still read from memory (ADR-0015). The cache is refreshed whenever this node writes, and otherwise
re-read on a 30-second interval, which is what lets a snapshot written by the scheduling server appear on the
front-end servers.

### Upgrading from a file-backed install

A site that stored its connections on disk is imported into the database once, in the background, shortly after the
Starter Kit starts — on the scheduling server only. It is attempted immediately and again on each sync cycle,
because the server role is often still unknown at the moment the background service starts. The import is idempotent, it skips an
install that already has connections in the database, and **it never deletes the files**, so setting `Storage` back
to `FileSystem` returns the site to exactly its previous state. Tokens are copied as their encrypted payloads:
nothing is decrypted during the import, so a payload this host cannot decrypt stays unreadable and is a key-ring
problem, not an import problem.

## Curated post URLs

Curated URLs render as linked tiles without images: showing a public post's image needs Meta's oEmbed API and an app
token, which this release does not use.

## Licensing

Feature key: `umbfy.component.instagram-feed` (Blocks group). Element alias: `umbfyInstagramFeed`.
Development hosts keep every feature unlocked (existing 0.99 rules).

## Block

Alias `umbfyInstagramFeed` — layouts **grid**, **carousel**, **masonry**. Uses Theme Designer / Component Design for section chrome.
Starter-kit JSON type: `instagram` (or `instagramFeed`); the Blank kit's component library shows it with a Follow
username until an account is connected.

## External blockers

Live OAuth against a Meta app and App Review for `instagram_business_basic` require credentials outside this repo.
Automated tests use mocked Graph responses. Live authorization is **BLOCKED** until a Meta app is configured.
