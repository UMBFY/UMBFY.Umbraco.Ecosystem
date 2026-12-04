# Representative website fixtures (PR A)

Synthetic UMBFY-style service content for automated validation. **Not** Starter Kit aliases —
Content Studio must stay independent of Starter Kit.

## Contents

| File | Purpose |
| --- | --- |
| `schema-profiles.json` | Document/element type capability profiles (homepage, services, blog, contact, multilingual, Block Grid, unsupported) |
| `semantic-mappings.export.json` | Versioned mapping export (`content-studio-semantic-mapping-v1`) with mapped, unmapped and unsupported roles |
| `page-values.en.json` / `page-values.da.json` | Synthetic property values for EN/DA cultures |

## Intentional coverage

- Homepage, service listing, service detail, blog article, contact page
- Multilingual cultures (`en`, `da`)
- Short text, long text, rich text, SEO metadata, Block Grid, custom aliases
- Explicit mappings for generation-ready roles; unmapped and unsupported properties with reasons
- No production UMBFY website content; no credentials

## Out of scope here

Generation jobs, proposal persistence, draft application, live OpenAI inference, production site mutation.
