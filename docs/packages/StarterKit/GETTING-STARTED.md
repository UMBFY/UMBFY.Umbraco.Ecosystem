# Getting Started (0.103.0)

**Content › Getting Started** (the tab after Starter Sites; the Content section still opens where it did) shows, for each website, the steps to a finished site and whether each one is done, plus
a short Help guide. It is a dashboard tab beside Starter Sites: nothing opens on its own, existing sites are never
interrupted, and it can be reopened at any time (V1 issue #267).

## The checklist

The status is read from the website's own content every time the tab opens (or **Check again** is pressed). Nothing
about setup progress is stored, so a step is done exactly when the website has it, however it was done: by a starter
site, by hand, by a clone or by a script. Partial progress is therefore always safe.

| Step | Done when | Opens |
| --- | --- | --- |
| Create your website | (Only when there is no website.) | Starter Sites (create or clone) |
| Add your company name and logo | Site Settings › Company has a Site Name and a Logo | Site Settings |
| Choose the look | Site Settings › Design › Theme is picked | Site Settings |
| Build the main menu | The website shows a main menu: entries in the menu picked by the Website Header (or Site Settings), manual links in Site Settings, or visible pages below Home (an empty menu is the automatic menu) | That menu |
| Set the header and footer | Site Settings has a Website Header and a Website Footer | Site Settings |
| Write the home page | Home has at least one block | Home |
| Connect a domain *(optional)* | Home has an assigned domain or Site Settings › Domains has a primary domain | Site Settings |
| Review and publish | Home is published and has no unpublished changes | Home |

- Values are the **saved** ones (what the editor sees), in any language for multilingual Homes.
- A website without Site Settings shows that first, on every step that needs them.
- The step to do next is highlighted; the optional domain step never blocks **Ready**.

## Who sees what

- Requires access to the Content section (`SectionAccessContent`).
- Administrators see every website. Other users see the websites inside their content start nodes; a start node
  below Home does not show that website.
- Creating a website stays an administrator action (Starter Sites); other users are told to ask one.
- The checklist only links to editors; Umbraco's own permissions apply there.

## Help guide

Nine short topics, kept inside the package so they work offline and in every installation: building pages with blocks,
changing the look, reusable section and button styles, spacing across the website, menus/header/footer, forms and
enquiries, search engines and sharing, several websites and domains, upgrades and installation status. Each topic is a
disclosure button (`aria-expanded`, keyboard operable).

The three theme topics (`look`, `styles`, `spacing`) describe the native theme tabs as they actually are, so they must
stay in step with the schema: `GettingStartedHelpTests` fails if a tab in `NativeThemeProperties.Tabs` is renamed or
added without the guide naming it, if the names an editor sees on a theme (`Based on`, the read-only `Stored design`,
`Base Content Section`, `Base Button`, `Section style`) stop being explained, or if the guide stops drawing the
distinction between **None** (no space at all) and an empty value (follow the theme's own default).

## API

`GET /umbraco/management/api/v1/umbfy/starter-kit/getting-started`

```json
{
  "canCreateSites": true,
  "websites": [
    {
      "homeKey": "…", "name": "Acme", "completed": 4, "required": 6, "isComplete": false,
      "steps": [
        { "id": "branding", "title": "Add your company name and logo", "done": true, "optional": false,
          "hint": null, "actionLabel": "Open Site Settings", "target": "document", "targetKey": "…" }
      ]
    }
  ],
  "createWebsite": null
}
```

Step ids: `branding`, `look`, `menu`, `header-footer`, `homepage`, `domain`, `publish` (and `create` in
`createWebsite`). Read-only; no write endpoints.

## Code

- `SiteBuilder/Onboarding/WebsiteSetupGuide.cs`: the rules (pure, unit-tested in `Sk103GettingStartedTests`).
- `SiteBuilder/Onboarding/WebsiteSetupStatusService.cs`: reads the facts from content; `WebsiteSetupAccess` filters by
  start nodes.
- `Api/StarterKitGettingStartedController.cs`, `Client/src/api/getting-started.api.ts` (help topics; `getting-started.api.test.ts` and `GettingStartedHelpTests` guard them),
  `Client/src/dashboards/getting-started.element.ts`.
