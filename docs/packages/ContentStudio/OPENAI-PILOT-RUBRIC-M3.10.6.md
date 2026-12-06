# Customer-owned OpenAI pilot rubric (M3.10.6)

Real inference remains **explicitly owner-authorized**. Do not use shared credentials or UMBFY-funded subscriptions. Sign in with ChatGPT remains non-operational pending official approval and adapter development.

## Preconditions

1. Durable Data Protection attested and Healthy on every node that will use credentials.
2. Customer-owned OpenAI API connection created, verified and consented for the target website.
3. Content Mapping write-eligible for the fields under test.
4. Fake AI path validated first (Playwright / unit) so failures are attributable to model quality, not Studio plumbing.

## Human content-quality rubric

Score each generated draft field **1–5** (integer). Do not invent percentages. Record evidence (proposal id, field, culture, model).

| Criterion | 1 | 3 | 5 |
| --- | --- | --- | --- |
| Business accuracy | Contradicts profile / knowledge | Mostly aligned with minor gaps | Faithful to approved business context |
| Brand consistency | Wrong voice/tone | Acceptable with edits | Matches brand guidance |
| SEO relevance | Ignores SEO roles/constraints | Usable with tweaks | Role-appropriate SEO fields |
| Natural language quality | Awkward / unusable | Readable | Natural and editorial-ready |
| Factual reliability | Fabricates claims | Cautious / mostly grounded | No unsupported claims |
| Semantic property targeting | Wrong field/role | Mostly correct | Exact role → property targeting |

## Pass rule

Mark “real inference / content quality” as **passed** only when an owner-authorized run is scored and archived. Otherwise record **Not validated**.
