# Site provisioning: clone a website, domains and editor groups (0.24.0, SK-08.5)

Agencies and SaaS platforms launch many similar websites. 0.24.0 adds two things to the **Starter Sites**
dashboard (Content section):

- **Clone a website:** a complete, independent copy of an existing site.
- **Editor group:** a per-site group for clients, either with the copy or with a new site from a kit.

Both are administrator-only.

## 1. Clone a website

**Content › Starter Sites › Clone a website:** pick a website, give the copy a name, optionally add its
domains, and click **Copy website**.

| What | Result |
| --- | --- |
| Pages | The whole page tree, in order, published where the original is published |
| Settings | A new Site Settings node with copies of the original's own **Navigation** (menus, headers, footers) and **Designs** (themes) |
| References | The copy's settings link, menus, headers, footers, themes, page Layout picks, links between its pages, and links inside blocks point to the **copies** |
| Names | Home and settings take the new name; "CampCo theme" becomes "CampCo Europe theme"; Site Name is updated |
| Domains | Optional domains are assigned to the new Home. The **Primary Domain** is the one entered, or else the first domain. Optional **Test & Staging Domains**. Domains of the original are never copied |
| Shared | Images (media), Global Defaults and anything they hold, and links to other websites stay shared |
| Original | Not changed |

Afterwards the copy behaves like any other website. Its pages may only pick menus, headers, footers and
themes from its own folders or from Global Defaults. Picking one from the original site is refused on save,
like for any other website.

**Refused before anything is created:** an empty name, a source that isn't a website, a domain that is
invalid or already in use, and an invalid staging domain.

### How references are rewritten

`DocumentKeyRemapper` replaces every document key of the original that has a copy, in the notation it was
stored in (`umb://document/…`, a dashed or 32-character key, upper or lower case), in every property value of
the copies. Keys it doesn't know (media, blocks, other sites) are left alone.

Validated on CampCo:
- **0** references to the original remain in the copy;
- **86** references point at the copy's own nodes;
- all 11 pages return 200 on the copy's domain;
- the canonical URL uses the copy's primary domain;
- the copy has its own theme stylesheet.

## 2. Editor groups

Tick **Create an editor group for this website** when creating a website from a kit or copying one.

| | |
| --- | --- |
| Name / alias | "{Site} Editors" / `umbfy{Site}Editors` (a number is added if it already exists) |
| Sections | Content and Media |
| Content start node | The website's Home: editors see and edit only that site |
| Media start node | The site's own media folder for kits. Copies share the original's images, so their media is not restricted |
| Permissions | The same as Umbraco's built-in **Editors** group (or Umbraco's defaults if that group was changed) |
| Settings | Not accessible. Global Configuration (company details, navigation, design, domains, analytics) stays with administrators, so a client can't change a production setting by accident |

Add users to the group under **Users** (Create › User › User group).

Validated with a real user in the group:
- only Content and Media are visible, and the tree starts at the site;
- they can publish its pages;
- opening another site's page is refused by the server (403).

## 3. API (administrators only)

| Method | Path (`/umbraco/management/api/v1/umbfy/starter-kit/starter-sites/…`) | |
| --- | --- | --- |
| GET | `sites` | Websites that can be cloned: key, name, domains, settings name, page count |
| POST | `sites/clone` | `{ sourceHomeKey, siteName, hostnames[], primaryDomain?, stagingDomains[], createEditorGroup }` |
| POST | `` (create from a kit) | Now also accepts `createEditorGroup` |

Editors calling these endpoints get 403.

```csharp
public class Onboarding(ISiteProvisioningService provisioning)
{
    public Task<SiteProvisioningResult> LaunchClientAsync(Guid templateHome, string client, string domain, int userId, Guid userKey) =>
        provisioning.CloneAsync(new SiteCloneRequest(templateHome, client, [domain], CreateEditorGroup: true), userId, userKey);
}
```

## 4. Limitations

- A copy shares the original's images. To give a copy its own images, upload new ones in a new media folder.
- An editor group has one content start node: the website's pages. Editors who must also change settings
  need a second group with access to Global Configuration, or administrator rights.
- The copy is made in one transaction. On a large site (thousands of pages), expect it to take as long as
  copying those pages in the backoffice.
