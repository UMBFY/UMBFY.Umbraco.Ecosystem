# @umbfy/umbraco-shared-backoffice

Framework-free helpers shared by every UMBFY backoffice client (`src/Extensions/*/…/Client`). Private to this
monorepo; it is bundled into each package's `App_Plugins` output, so consumers never install it.

## What belongs here

Pure TypeScript that more than one package needs and that can be unit tested without a browser: page
arithmetic, formatting rules, small guards.

## What does not belong here

**Custom elements.** Each UMBFY package ships its own `App_Plugins` bundle and is versioned independently, so a
custom element defined here would be bundled into several RCLs and the first one loaded would win
`customElements.define` — a site with Content Guard 1.1 and Environment Manager 1.3 would silently run one
package's element inside the other. Elements therefore live in the package that owns them, with a
package-prefixed tag (`umbfy-list-pager`, `umbfy-em-list-pager`), and share only the logic from here.

Umbraco's own components (`uui-*`) are already shared — they come from the backoffice and are externalised at
build time — so building package elements on top of them is what keeps the suite looking like one product.

## Paging

`paging.ts` is the one definition of how an UMBFY list pages. Every input is treated as hostile: a server that
returns `total: -1`, a page size of `"abc"` persisted by an older build, or a `skip` left over from a wider
result set degrades to a sane page instead of an empty list with no way back.

```ts
import { resolvePaging, readPaginationEventPage, skipForPage, UMBFY_PAGE_SIZES } from "@umbfy/umbraco-shared-backoffice";

const paging = resolvePaging({ skip, take, total, itemsOnPage: items.length });
// → { page, pages, skip, take, total, range: { from, to, total }, hasPrevious, hasNext, isPaged }
```

Note that Umbraco's `<uui-pagination>` takes a **page count** in `total`, not an item count — pass
`paging.pages`, and read the clicked page back with `readPaginationEventPage(event)`.

`resolvePaging` also returns a **clamped** `skip`. When it differs from the `skip` that was requested, the
result set shrank under the page in view; re-query with the clamped value rather than rendering an empty page.

Range labels are returned as numbers (`range.from` / `range.to` / `range.total`), never as a formatted string,
so each package localises through its own `paging_range` key.

## Scripts

```bash
npm run check --workspace @umbfy/umbraco-shared-backoffice   # tsc --noEmit
npm run lint  --workspace @umbfy/umbraco-shared-backoffice
npm run test  --workspace @umbfy/umbraco-shared-backoffice   # vitest, node environment
```

Consumers resolve this package from source (`exports` points at `src/index.ts`), so there is no build-order
dependency: a package's own `tsc` and `vite build` typecheck and bundle these sources directly.
