# Content Studio scoring policy (provisional)

Policy version: `content-health-v1-provisional`

> **Owner approval gate.** Every weight, threshold and range on this page is **provisional**. They are implemented so
> the feature can be exercised end to end, but they have not been approved by the package owner. Do not present the
> scores as a production capability, a certification, or a search-ranking or accessibility-compliance claim until the
> owner approves the policy (issue #366, ADR-0018 is still Proposed). Approving or changing the policy means a new
> policy version string, an updated copy of this page and a CHANGELOG entry; scores from different versions are not
> comparable.

The source of truth is `Health/Scoring/ScoringPolicy.cs` and `Health/Scoring/ScoringCalculator.cs`. If this page and
the code disagree, the code wins and this page is a bug.

## What a score means

A score describes **how many of the applicable, assessable rules a page passes**. It is computed from configured
content and editorial metadata (property values), not from rendered HTML, crawled pages, search results or user
testing. A high score does not mean a page ranks well or is accessible; a low score means specific, listed rules
failed.

## Category weights

| Category | Id | Weight |
| --- | --- | --- |
| Content quality | `contentQuality` | 0.30 |
| SEO readiness | `seoReadiness` | 0.30 |
| Accessibility & media | `accessibilityMedia` | 0.20 |
| Structure & trust | `structureTrust` | 0.20 |

The weights sum to 1.0 (a test asserts it).

## Rule statuses

| Status | Counts toward the score? | Meaning |
| --- | --- | --- |
| `pass` | Yes, as a pass | The rule was evaluated and the page satisfies it. |
| `fail` | Yes, as a fail | The rule was evaluated and the page does not satisfy it. Only failed rules are reported as findings. |
| `notApplicable` | No | The rule does not apply (for example thin-content on a contact page, or no media pickers). Excluded from coverage and scores. |
| `unknown` | Reduces coverage only | Not enough information to decide (no semantic mapping, unparseable payload, no sibling index). Never counted as a failure. |
| `permissionRestricted` | Reduces coverage only | The user cannot read a property the rule needs. Never counted as a failure. |
| `evaluationError` | Reduces coverage only | The rule threw. Logged server-side; never counted as a failure. |

Unassessed statuses (`unknown`, `permissionRestricted`, `evaluationError`) are shown to editors as "Not assessed" so
they can see what the score does not cover.

## Calculation

1. **Category score** = `100 × passed / (passed + failed)` over the category's rules, rounded to one decimal. A
   category with no passed or failed rules has **no score** (`null`), not 0 and not 100.
2. **Coverage** = `(passed + failed) / (passed + failed + unknown + permissionRestricted + evaluationError)` across
   all scored rules of the page. Not-applicable rules are excluded.
3. **Minimum coverage** = `0.35`. Below this, or when no rule was scorable at all, the page has **insufficient
   evidence** and its overall score is `null`.
4. **Overall score** = weighted average of the category scores that exist, normalised by the weights that were
   actually used, rounded to one decimal. Categories without a score do not pull the result up or down.
5. A page with **no findings at all** (empty input) is *insufficient evidence*, never 100.

### Priority

| Priority | Condition |
| --- | --- |
| `high` | At least one failed rule with severity `critical`. |
| `medium` | At least one failed `warning`, or an overall score below the improvement threshold. |
| `low` | Otherwise. |

### Thresholds

| Constant | Value | Used for |
| --- | --- | --- |
| `MinimumCoverageRatio` | `0.35` | Minimum decided/scored ratio to publish a score. |
| `ImprovementThreshold` | `80` | Overall score below this counts a page as "needing improvement" and gives `medium` priority. |
| SEO title advisory range | 15–70 characters | `seo.title-length-advisory` (guidance, not a search-engine limit). |
| SEO description advisory range | 50–170 characters | `seo.description-length-advisory` (guidance, not a search-engine limit). |
| Thin-content word floor | 40 words | `content.thin-content-advisory`, only with an explicit main-content mapping. |

### Site summary

The summary (`GET …/health/summary`, also embedded as `health` in `GET …/overview`) covers up to
`ContentHealthQuery.MaxScan` (500) authorized pages.

- `averageOverallScore` is the mean of page overall scores that exist. It is **withheld** (`null`, with
  `insufficientEvidence: true`) when the scan was truncated, when no page has a score, or when the average coverage is
  below the minimum coverage.
- `pagesNeedingImprovement` counts pages with a critical or warning failure, or an overall score below 80.
- `highPriorityFindingCount` is the number of failed `critical` rules across assessed pages.
- `recommendedActions` are up to five distinct remediation texts from the most severe failed rules.

## Changing the policy

1. Obtain explicit owner approval for the new weights/thresholds (this page is the proposal record).
2. Change `ScoringPolicy` and bump `ScoringPolicy.Version`.
3. Update `ScoringCalculatorTests` expectations, this page, `CONTENT-HEALTH.md` and the CHANGELOG.
4. If the change contradicts ADR-0018, add a superseding ADR in the same PR.
