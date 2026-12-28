# Marketing integrations (0.16.0)

SK-09 connects websites to newsletter and CRM tools, and adds consent-gated marketing pixels.

- Editors: [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) § 9, "Newsletter and marketing tools".
- Cookie banner and analytics: [WEBSITE-SETTINGS.md](./WEBSITE-SETTINGS.md), Privacy & Analytics.

| Tool | Signups go to | Double opt-in |
| --- | --- | --- |
| Mailchimp | Audience (upsert by subscriber hash, tags) | Site's choice (`pending` status) |
| Brevo | List | Site's choice (needs `DoubleOptInTemplateId`) |
| HubSpot | Form submission (Forms API, `hutk` cookie, UTM in page URI) | HubSpot subscription settings |
| Klaviyo | List (profile import + subscription job) | The list's opt-in setting |
| Kit (ConvertKit) | Form | The form's settings |
| ActiveCampaign | List (contact sync + list membership) | Not available through the API |
| MailerLite | Group | Not available through the API |
| Webhook | Any URL (Zapier, Make, n8n, Power Automate, your CRM), HMAC-signed | Flag in the payload |

---

## 1. Connections: API keys stay in configuration

Editors never see or paste API keys. A developer adds **connections** to configuration: appsettings,
environment variables, Azure App Configuration or Key Vault. Editors then pick a connection and a list.

```json
"UMBFY": {
  "StarterKit": {
    "Marketing": {
      "Connections": {
        "newsletter": { "Provider": "mailchimp", "DisplayName": "Newsletter", "ApiKey": "…-us21" },
        "crm":        { "Provider": "hubspot", "PortalId": "1234567", "ApiKey": "pat-eu1-…" },
        "brevo":      { "Provider": "brevo", "ApiKey": "xkeysib-…", "DoubleOptInTemplateId": "12" },
        "klaviyo":    { "Provider": "klaviyo", "ApiKey": "pk_…" },
        "kit":        { "Provider": "kit", "ApiKey": "kit_…" },
        "ac":         { "Provider": "activecampaign", "ApiKey": "…", "Url": "https://acme.api-us1.com" },
        "mailerlite": { "Provider": "mailerlite", "ApiKey": "eyJ…" },
        "zapier":     { "Provider": "webhook", "Url": "https://hooks.zapier.com/…", "Secret": "long-random" }
      },
      "TimeoutSeconds": 10,
      "StoreSignups": true,
      "MaxDeliveryAttempts": 5,
      "MaxSignupsPerWindow": 5,
      "RateLimitWindowMinutes": 10
    }
  }
}
```

As environment variables: `UMBFY__StarterKit__Marketing__Connections__newsletter__ApiKey=…`.

- Connections are read on every use, so a configuration change applies without a restart.
- A misconfigured connection (unknown provider, malformed key, missing portal id) is reported in the
  backoffice editor and in preview, never to visitors.
- Each provider talks only to its own fixed API host. ActiveCampaign and webhook URLs must be https
  (http only for localhost).
- An API key typed on a website (Newsletter list) is stored with the content. Umbraco's Content Delivery API returns `null`
  for that field, but anyone who may edit the settings can read it, so prefer a connection from configuration.
- API keys never reach the browser and are never logged. Logged emails are masked: `j***@example.com`.

## 2. Where signups go

```
Website Settings
└─ ⚙ Acme › Marketing › Newsletter                this site
       ▲
Newsletter Signup block › Delivery › Use a Different List    this block only (wins)
```

The **Newsletter** property (`newsletter`, `Umbraco.Plain.Json`, UI `Umbfy.StarterKit.PropertyEditorUi.NewsletterTarget`) stores:

```json
{ "connection": "newsletter", "listId": "a1b2c3", "listName": "Customers", "doubleOptIn": true, "tags": ["website"] }
```

The editor lists the configured connections, then reads that tool's lists live: audiences, lists,
forms or groups. When the tool can't be reached, the editor offers to enter an id by hand. The
connection and list are always read from published content on the server, never from the visitor's post.

## 3. The Newsletter Signup block

`umbfyNewsletterSignup` (Conversion group):
- **Content:** heading, intro, name fields (none / first / first and last), consent checkbox text, privacy link, button text, thank-you and check-your-inbox messages.
- **Delivery:** an optional list override.
- **Settings:** style (stacked, inline, card or banner) plus the usual appearance and advanced settings.

- **Hidden until configured:** visitors never see a form that can't work. Editors see why in preview.
- **Stays output-cacheable:** unlike the contact form, the signup carries no antiforgery token, so a
  signup in a footer band doesn't make every page uncacheable. Abuse protection:
  - honeypot;
  - signed timing token (minimum fill time, maximum age);
  - per-IP rate limit;
  - the tool's double opt-in, which stops anyone subscribing someone else.
- Posts to `POST /umbraco/umbfy/forms/newsletter`. It works without JavaScript (redirect with `?umbfy-newsletter=sent|error|rejected`).
  With JavaScript the form updates inline (`umbfy-forms.js`).

**Contact forms** have a **Newsletter Checkbox Text** (`newsletterOptIn`). When the visitor ticks it, the
enquiry is sent as usual, and they are also added to the website's newsletter, tagged `contact-form`. The
enquiry never depends on that succeeding.

## 4. Delivery, consent records and retries

1. Each signup is stored in `umbfyStarterKitNewsletterSignup` before delivery. The record holds:
   - the email and names;
   - the connection and list;
   - the **consent text the visitor agreed to, and when**;
   - the page URL and campaign tags;
   - the status: pending, delivered, failed or rejected.

   IP addresses are passed to the tool once (some tools record them as consent evidence) and never stored.
2. Delivery happens straight away, within `TimeoutSeconds`.
3. **Rejected** means the tool refused the address for good: invalid, previously deleted, or a compliance
   hold. The visitor is asked for another address, and the signup is not retried.
4. **Failed** covers an outage, a timeout, or a bad key or configuration. The visitor still sees the
   thank-you message. A background service retries every 10 minutes, up to `MaxDeliveryAttempts`
   times, for 3 days. It runs only on the scheduling server, or on a single server.
5. **Mailchimp:** people who unsubscribed earlier get a fresh confirmation email instead of being
   silently re-subscribed. People Mailchimp marked as undeliverable (cleaned) are rejected.

`GET /umbraco/management/api/v1/umbfy/starter-kit/marketing/signups?skip=0&take=50` lists recent signups (only those from pages the user can open)
for the backoffice. `…/marketing/connections` and `…/marketing/lists?connection=` back the editor; they
never return keys.

### Webhook payload

```http
POST https://hooks.example.com/…
X-Umbfy-Event: newsletter.subscribe
X-Umbfy-Timestamp: 1791633600
X-Umbfy-Signature: sha256=<hex HMAC-SHA256(secret, timestamp + "." + body)>
```

```json
{
  "event": "newsletter.subscribe",
  "email": "jane@example.com", "firstName": "Jane", "lastName": null,
  "list": "customers", "doubleOptIn": true, "tags": ["website"],
  "source": { "url": "https://www.example.com/blog/", "name": null },
  "consent": { "text": "Yes, send me the newsletter…", "at": "2026-10-10T12:00:00.0000000+00:00" },
  "attribution": { "utm_source": "linkedin", "utm_campaign": "spring", "landing_page": "/blog/" }
}
```

Verify the signature before trusting a request, and reject old timestamps.

## 5. Campaign attribution (UTM)

`umbfy-forms.js` sends these with every contact form and newsletter submission:
- `utm_source`, `utm_medium`, `utm_campaign`, `utm_term` and `utm_content`;
- `gclid`, `fbclid` and `msclkid`;
- the landing page, and the referrer when it is external.

- **Without consent**, only the current page's URL is used. Nothing is stored in the browser.
- **With analytics or marketing consent**, the first campaign of the session is remembered across
  pages in `sessionStorage`, so a visitor who lands on `/?utm_campaign=spring` and signs up two pages
  later is still attributed.
- The server only accepts those field names, keeps values to 500 printable characters, and stores them
  with the signup.
- Tools receive the tags where they can: Klaviyo profile properties, the HubSpot and Kit page URL, and
  the webhook `attribution` object.

## 6. Marketing pixels (consent-gated)

Website Settings › **Marketing** (each website's own):

| Field | Format | Needs consent |
| --- | --- | --- |
| Meta (Facebook) Pixel ID | digits | marketing |
| Google Ads Tag ID | `AW-123456789` | marketing (Consent Mode v2) |
| LinkedIn Insight Partner ID | digits | marketing |
| TikTok Pixel ID | letters and digits | marketing |
| Microsoft Clarity Project ID | letters and digits | analytics |
| Hotjar Site ID | digits | analytics |

- **Validation:** IDs are checked on the server. An invalid ID switches that pixel off and is explained in preview only.
- **Banner:** configuring any pixel turns the cookie banner on.
- **Loading:** `umbfy-consent.js` loads each tag only after the matching consent, never in preview, and never on test or staging domains.
- **Withdrawal:** withdrawing consent reloads the page, so nothing keeps running.
- **Conversions:** a successful form or signup dispatches `umbfy:conversion` (`{ type: "contact" | "newsletter" }`). The consent script turns it into these events, for the tools that are loaded:
  - Google `generate_lead`;
  - Meta `Lead`;
  - TikTok `SubmitForm`;
  - Plausible `Lead`.

  Your own scripts can listen to the same event.

## 7. Adding a tool

Implement `INewsletterProvider` (or derive from `NewsletterProviderBase`) and register it:

```csharp
builder.Services.AddSingleton<INewsletterProvider, MyCrmProvider>();
```

Its `Id` is the `Provider` value in configuration. Return `Rejected` only for permanent refusals, and
`Failed` for anything worth retrying.
