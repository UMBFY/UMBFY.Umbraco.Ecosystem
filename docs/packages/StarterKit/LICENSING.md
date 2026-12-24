# Licensing: plans and domain licences (0.99)

> Two ways to license a site, using the same feature keys:
> - **Licence keys** you issue yourself (Plans & licences, below).
> - **UMBFY portal subscriptions**, which reach the site through the UMBFY Hub (see "Licences from the UMBFY portal").

You sell the Starter Kit in **plans** (packages). A plan is a set of features: blocks, modules, looks (themes) and
starter kits. A customer's website gets a **licence** for its production domain, and the website then offers and
shows only what its plan includes.

| Who | Where | What they do |
| --- | --- | --- |
| UMBFY (you) | Your own Umbraco install that holds the private signing key | Create plans by ticking features; issue a licence for a customer's domain |
| Customer / agency | The customer's website: Content › Starter Sites › **Licence** | Paste the licence key; see the plan and what it includes |

## Features

Every feature has a stable key that issued licences carry (`Licensing/UmbfyFeatureCatalog.cs`).

| Group | Features | In a plan? |
| --- | --- | --- |
| **Basics** | Sections, columns, images and spacers; Text; Hero; Contact form and search results; Neutral look; Blank website | Always included, in every plan and without a licence, so a site never loses its layout |
| **Blocks** | Feature Grid, Card Grid, Content + Media, Call to Action, Accordion (FAQ), Tabs, Testimonials, Statistics, Logo Cloud, Pricing, Icon List, Image Gallery, Video, Page Listing, Team, Process, Case Studies, Countdown, Schedule, Map & Location, Safe Embed, Code Block, Newsletter Signup | Chosen per plan |
| **Modules** | **Blog & articles** (article pages); **Phone bottom bar** (Header Design › Bottom dock) | Chosen per plan |
| **Looks** | Studio, Launch, Harbor, Advisor | Chosen per plan |
| **Starter kits** | Agency & Studio, SaaS & Product, Local Business, Consultant | Chosen per plan |

Header and footer items are never licensed.

## What a plan changes on a website

| Where | Feature in the plan | Feature not in the plan |
| --- | --- | --- |
| Backoffice › Add block | Offered | Not offered (the Block Grid and Block List configurations reach the backoffice without it) |
| Pages that already contain the block | Shown | **Hidden** from visitors; the content is kept, so it returns when the plan includes it again. In preview, editors see a note explaining why. |
| Blog & articles | Article pages shown, listed and in the sitemap | Article pages answer with the site's 404 page, are left out of Page Listing and the sitemap, and **Create** no longer offers Article |
| Phone bottom bar | The dock shows | The header behaves as if the dock were off (its own menu button stays) |
| Starter Sites › Create a website | Kit or look can be used | Shown with "Not in your plan" and cannot be used (the API refuses it too) |

Cached pages are cleared when licences change, so a new or ended plan shows at once.

## Which hosts a licence covers

A licence is issued for one or more **production domains**, e.g. `harbor-physio.com`.

| Host | Covered as | Example |
| --- | --- | --- |
| The domain and its `www.` host | Production | `harbor-physio.com`, `www.harbor-physio.com` |
| A one-label staging, UAT or test subdomain | Non-production | `staging.`, `stage.`, `stg.`, `uat.`, `test.`, `testing.`, `qa.`, `dev.`, `development.`, `preview.`, `acc.`, `acceptance.`, `sandbox.`, also with digits or a suffix: `uat2.`, `preview-eu.` |
| Extra non-production hosts named in the licence | Non-production | `harbor-uat.azurewebsites.net` |
| Any other subdomain | Not covered | `shop.harbor-physio.com` gets the Basics only |
| Local development | Every feature, no licence needed | `localhost`, `127.0.0.1`, `*.localhost`, `*.local`, `*.test` |

**The backoffice:**
- On a licensed host, it offers exactly that host's plan.
- On another non-development host, it offers what any licence on the install includes.
- On a development host, it offers everything. The Licence tab says so, and the live domain still gets only its plan.

## Expiry

- **Grace period:** an expired licence keeps working for **14 days**. The Licence tab shows a warning during that time.
- **After the grace period:** the site falls back to the Basics.

Licences are checked offline, with no call home. Each server re-reads the licences every 5 minutes, so on a
load-balanced site a key pasted on one server reaches the others within 5 minutes.

## Customer: adding a licence

Content › Starter Sites › **Licence** (administrators):

1. Paste the key (it starts with `UMBFY1.`) and choose **Add licence**.
2. The tab shows the plan, who it is licensed to, the end date and every feature (included or locked).
3. A licence added in the backoffice can be removed there. Adding a renewed key with the same licence id replaces the
   old one.

Keys can also be deployed with the site, e.g. from Key Vault or an environment variable, so a new server is licensed
before anyone opens the backoffice:

```json
"UMBFY": { "StarterKit": { "Licensing": { "Keys": [ "UMBFY1.…" ] } } }
```

## UMBFY: issuing licence keys in Admin (production)

Production keys are issued in **UMBFY Admin › Licence keys** (finance role). The private key never leaves Azure Key
Vault: the Ecosystem API asks Key Vault to sign each key and only ever sees the signature.

- **Issue a key:**
  - Fields: plan (any active plan of a product with a feature catalogue), customer, production domains, optional
    staging or UAT hosts, end date.
  - The key carries the plan's features as they are now. Domains are normalised (`https://WWW.Contoso.com/` becomes
    `contoso.com`). Local development hosts are refused, because they never need a key.
- **Record:** every key is stored (table `IssuedLicenceKeys`) with who issued it, and audited as `LicenceKeyIssued`.
- **API:**
  - `GET /api/admin/v1/licence-keys`: signing status, plans and issued keys.
  - `POST /api/admin/v1/licence-keys`: issue a key.

### Signing in Azure Key Vault

1. **Create a vault:** Premium SKU for an HSM-backed key, with purge protection and soft delete on.
2. **Create the key:** `az keyvault key create --vault-name <vault> --name umbfy-starterkit-2027-1 --kty RSA-HSM
   --size 3072 --ops sign verify`. The key is created non-exportable.
3. **Grant access:** give the Ecosystem API's managed identity the **Key Vault Crypto User** role on that key only.
   Nobody needs Crypto Officer day to day.
4. **Ship the public key:** `az keyvault key download --vault-name <vault> --name umbfy-starterkit-2027-1 --encoding
   PEM --file umbfy-starterkit-2027-1.public.pem`. Add the file to `Licensing/Keys/` in the package and release.
5. **Configure the API:**

   ```json
   "Ecosystem": { "LicenceSigning": {
     "KeyId": "umbfy-starterkit-2027-1",
     "KeyVaultKeyId": "https://<vault>.vault.azure.net/keys/umbfy-starterkit-2027-1",
     "ManagedIdentityClientId": "<client id of a user-assigned identity, if not system-assigned>"
   } }
   ```

   `KeyId` is the name packages know the public key by. `KeyVaultKeyId` may pin a key version. Signing uses
   `DefaultAzureCredential`, so locally it uses your `az login`.
6. **Keep a standby key:** create a second key (`…-2027-2`) and ship its public key from the start. If the first is
   ever compromised, switch `KeyVaultKeyId` and `KeyId` to the standby and remove the old public key in the next
   release, with no wait for customers to install a package that knows the new key.

**Production refuses private keys in configuration:** with `PrivateKeyPem` or `PrivateKeyFile` set, the API fails at
startup. Those settings are for development and tests only.

Before the first public release, create a fresh Key Vault key and ship its public key. Any key that was ever on a
laptop or CI runner should not sign customer licences.

## Starter Kit issuer (development and offline)

The Starter Kit's own issuer, in the backoffice, is for development and air-gapped installs. Issuing there works only
where the **private** signing key is configured. Never commit the key; use user secrets or an environment variable:

```json
"UMBFY": { "StarterKit": { "Licensing": { "Issuer": {
  "PrivateKeyFile": "/secure/umbfy-starterkit-2026-1.private.pem",
  "KeyId": "umbfy-starterkit-2026-1"
} } } }
```

(or `PrivateKeyPem` with the PEM text, e.g. `UMBFY__StarterKit__Licensing__Issuer__PrivateKeyPem`).

The Licence tab then also shows **Plans & licences**:

- **Plans:**
  - Name, description, and a tick for every block, module, look and kit.
  - When a ticked starter kit uses features the plan leaves out, the editor warns. **Add what the kits need**
    completes the plan.
- **Issue a licence:**
  - Fields: plan, customer, production domain, optional extra staging or UAT hosts, end date.
  - The result is a one-line key to send to the customer, and every issued key stays in the list to copy again.
- **Changing a plan:** applies to licences issued after the change. To change an existing customer's features,
  issue a new key from the updated plan.

Plans and the issue log are kept in Umbraco's key-value store on the issuing install.

### Keys and rotation

- **Public half:** ships in the package as `Licensing/Keys/{keyId}.public.pem`, and only licences signed with a key
  the package ships are accepted.
- **Rotating to a new key:**
  1. Add the new public key file.
  2. Release the package.
  3. Point `Ecosystem:LicenceSigning` at the new key (or configure the private key and `KeyId` on a Starter Kit
     issuing install).

  Keys issued with the old key keep working for as long as its public key ships.
- **Making a key pair (development only; production keys are made in Key Vault):**

  ```bash
  openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out umbfy-starterkit-2027-1.private.pem
  openssl pkey -in umbfy-starterkit-2027-1.private.pem -pubout -out umbfy-starterkit-2027-1.public.pem
  ```

## Licence format

The format lives in `UMBFY.Umbraco.Shared` (`UmbfyLicenseKeyWriter`), so Admin and the Starter Kit issuer write
identical keys. The key is the shared UMBFY signed envelope (RS256, the same format Environment Manager uses), written as `UMBFY1.`
plus base64url of the envelope JSON. The payload is the shared `SignedLicensePayload`:

- `productId` = `UMBFY.Umbraco.StarterKit`
- `edition` = plan name
- `capabilities` = feature keys

It adds three fields that older readers ignore: `domains`, `nonProductionHosts` and `customerName`. Changing any part of
the key breaks its signature.

## API (administrators)

| Method | Path (`/umbraco/management/api/v1/umbfy/starter-kit/licensing`) | |
| --- | --- | --- |
| GET | `` | Plan for this backoffice host, every feature (on/off), installed licences |
| POST | `` | `{ key }`: add a licence |
| POST | `subscription/refresh` | Read the UMBFY portal subscription now (404 without the UMBFY Hub) |
| DELETE | `{id}` | Remove a licence added in the backoffice |
| GET | `issuer` | Issuing install: catalogue, kit requirements, plans, issued licences |
| POST | `issuer/plans` | `{ id?, name, description, features[] }` |
| DELETE | `issuer/plans/{id}` | |
| POST | `issuer/licences` | `{ planId, customer, domains[], nonProductionHosts[], expiresUtc }` |

## Licences from the UMBFY portal (UMBFY Hub)

With the UMBFY Hub package installed and the installation activated in the UMBFY portal, the Starter Kit also uses the
installation's **subscription**:

1. **Choose the features:** in Admin › Commerce › Plans › **Features included**, tick the blocks, modules, looks and
   kits the plan includes, or leave it on "Every feature of the product". When a ticked starter kit uses features the
   plan leaves out, the page says which; **Add what the kits need** ticks them. Customers see each plan's features on
   its card and in a **Compare plans** table in the portal.
2. **The site picks it up:** a customer subscribes and assigns the licence to their installation. The Starter Kit
   reads it about 15 seconds after the site starts and every 5 minutes after that, off the request path. The Hub asks
   the portal at most every 15 minutes (`UMBFY:Ecosystem:LicenseCacheMinutes`) and keeps the last licence usable
   offline for up to 72 hours. **Check subscription now** on the Licence tab asks the portal at once.
3. **Which hosts it covers:**
   - Every host this installation serves that has **no licence key of its own** gets the plan's features.
   - A licence key for a host wins over the subscription for that host.
   - Local development hosts still get everything.
4. **When it cannot be used** (suspended, revoked, expired after its grace period, unavailable): hosts without a key
   fall back to the Basics.

The Licence tab says where the plan comes from ("from your UMBFY subscription" or "from a licence key") and shows
the subscription (plan, state, valid until, a link to manage it in the portal, **Check subscription now**) above the
licence keys. The UMBFY Hub adds its section to the Administrators group on first start, so **Connect UMBFY Account**
(UMBFY › Overview) is there straight after install. Both sources can be used together, for example the portal for SaaS customers and offline keys for
agency-hosted sites.

## Free plans and their limits

A portal plan with billing type **Free** (see `docs/ecosystem/LICENSING-AN-INSTALLATION.md`) reaches every linked
website that reports the Starter Kit, with no checkout. It is set up like any plan:

1. **Features:** Admin › Commerce › Plans › **Features included**: tick what the free plan offers above the Basics
   (for example two looks and the Agency kit). Everything else is locked as described above.
2. **Limits per website:** lifetime totals the portal counts per website (one count per account and domain, so clearing
   the database does not reset it). No number is fixed in the package:

   | Key | What is counted | When it is refused |
   | --- | --- | --- |
   | `starter-kit.websites` | Starter Sites › **Create a website** and **Clone** | The request answers with the plan's message; nothing is created |
   | `starter-kit.pages` | A new **Page** or **Article**, created or copied in the backoffice | The save is cancelled with the plan's message; the editor's work stays in the open document |

   Example free plan: `starter-kit.websites = 1`, `starter-kit.pages = 10`.

**Rules**

- A limit applies only when the installation's subscription is usable, lists the key, and **no licence key** is
  installed on the site (a licence key's plan wins). A site with no plan at all keeps the Basics, uncounted.
- Pages that Create a website, Clone and the Component Showcase add are part of that website and are not counted again.
  Settings, navigation and design nodes are never counted. Deleting a page or website does not give its unit back.
- Without a limit nothing is sent to the portal and nothing waits. With a limit the portal is asked (through the UMBFY
  Hub) before the work: a portal that cannot be reached is **not** permission, and the message says to try again.
- Only the package id, the key and new ids are sent, never titles or content. A unit is confirmed when the work
  succeeded and released when it failed; one left unconfirmed is given back by the portal after 7 days.
- The Licence tab lists the limits under **UMBFY subscription**, with what is used ("1 of 1 used"), or only the total
  when the portal cannot be asked.
- Buying a plan later: the bought plan wins while it can be used; when it ends the site is back on Free with the units
  it had used.

## What this protects, and what it does not

The checks run on the customer's server. They stop a site from using features its plan does not include, and stop a
key from being moved to another domain or edited. As with any self-hosted .NET package, someone who changes and
rebuilds the package itself can remove the checks. The licence terms cover that case, not the code.
