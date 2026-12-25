# Content Studio: plans and licensing

Content Studio has a free plan and paid plans. The package contains **no numbers**: how many pages, connections or websites a
plan includes is set on the plan in the UMBFY portal, arrives with the licence, and can be changed there at any time.

## What needs a plan

| Always works, without a plan | Needs a plan (the free one is enough) |
| --- | --- |
| Reading pages, the content check and SEO score | Starting any work with AI |
| Reviewing, applying and undoing finished results | |
| Settings: connections, field mapping by hand, block settings | |

- A **local test site** (`localhost`, `*.test` and the other hosts of `UmbfyLicenseHosts`) needs no plan and counts nothing.
  Work without a browser uses `Umbraco:CMS:WebRouting:UmbracoApplicationUrl`. A site without any known address is not a test site.
- On any other site the free plan needs an UMBFY account: connect the site in the **UMBFY Hub**. See
  [LICENSING-AN-INSTALLATION.md](../../ecosystem/LICENSING-AN-INSTALLATION.md).

## Features and limits

These keys are written into licences. Add new ones, never rename or reuse one.

| Feature key | What | Suggested plans |
| --- | --- | --- |
| `content-studio.text` | Better text and SEO for existing pages, and field mapping | always included |
| `content-studio.pages` | Whole pages with Block Grid | Free, Pro, Agency |
| `content-studio.translation` | Translation | Free, Pro, Agency |
| `content-studio.pictures` | Pictures made by AI | Pro, Agency |
| `content-studio.brand-voice` | Business profile and brand voice | Pro, Agency |
| `content-studio.routing` | An AI model for each task, with fallback | Pro, Agency |

| Limit key | What | No line on the plan means |
| --- | --- | --- |
| `content-studio.pages` | New and translated pages together, in total for one website | no limit |
| `content-studio.connections` | AI connections that are switched on at the same time | no limit |

## Set up the plans (Admin › Commerce)

1. Product with package `UMBFY.Umbraco.ContentStudio`.
2. Plan **Free**: billing type Free, tick pages and translation, and under **Limits per website** start for example with
   `content-studio.pages = 5` and `content-studio.connections = 1`.
3. Plan **Pro**: every feature, 1 website, no limits. Plan **Agency**: the same, start for example with 5 websites.

## How pages are counted

- Before anything runs, the form shows how many pages are left, and a request for more than that is refused.
- A page is held when its job starts. It counts when the job has finished. A failed or stopped job, or a result that is rejected
  within 30 days, gives the page back.
- Writing a counted page or one of its sections again, or translating it into the same language again, costs nothing.
- One page in two new languages is two pages. Improving an existing page is never counted.
- The portal keeps the count for each installation, so installing the package again changes nothing.
- The site tells the portal how a job ended from its own list (`umbfyContentStudioPlanUse`), every 20 seconds and again until
  the portal has answered. Nothing is lost when the site restarts.

A site that was just connected or upgraded sees its plan at once: before Content Studio says no, it asks the portal again (at most
every 15 seconds). Other changes on a plan arrive within the licence cache of the Hub, 15 minutes by default.

## When UMBFY cannot be reached

| Plan | What happens |
| --- | --- |
| With a page limit | No new or translated pages until it answers. Everything else goes on for 72 hours |
| Without a page limit | Everything goes on for 72 hours (the offline licence of the Hub) |

When a plan ends, nothing is deleted. Work that was accepted is finished, and results can be reviewed, applied and undone. After a
change to a smaller plan the chosen models and extra connections stay stored; switch connections off until they fit the plan.

An offline licence key (`UMBFY1.…`) is not supported by Content Studio yet. It needs a production signing key for this product.

## What is sent to UMBFY

| Sent | When |
| --- | --- |
| Installation, its domain and the installed packages | as for every UMBFY package, by the Hub |
| A reference for each counted page: `page:{id}` or `translation:{page id}:{language}` | on a plan with a page limit |
| Whether that page was finished or given back | the same |

Never sent: content, page names, instructions, prompts, AI keys, or names of people. Those go only to the AI service that you connect.

## In the code

- `Licensing/ContentStudioFeatures.cs` is the list of keys. After a change, write the portal's copy again:
  `UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests --filter PortalCapabilityCatalog`
- `Licensing/PlanCheckedJobStore.cs` is the one place where the plan is enforced: every kind of AI work is stored through it.
  Services ask `IContentStudioPlan` earlier only to say so before a form is filled in.
- `Licensing/PlanUseSettler.cs` tells the portal how counted pages ended.
