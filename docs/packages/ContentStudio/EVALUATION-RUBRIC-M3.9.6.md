# Content Studio — M3.9.6 human evaluation rubric (A / B / C)

Use this rubric for **human** comparison of generated content. Score each dimension **0–3**.
Do **not** treat model self-evaluation as independent proof of accuracy.

## Versions under comparison

| Code | Definition |
| --- | --- |
| **A** | Existing live/draft website content on the target document |
| **B** | AI-generated content **without** Business Intelligence (`includeBusinessContext=false`) |
| **C** | AI-generated content **with** Business Intelligence (`includeBusinessContext=true`) |

Hold constant: target document, culture, property aliases / semantic roles, generation objective (e.g. Optimize SEO), and connection/model when comparing B vs C.

## Score scale

| Score | Meaning |
| --- | --- |
| 0 | Unacceptable / clearly wrong |
| 1 | Weak / several issues |
| 2 | Acceptable with minor issues |
| 3 | Strong / meets expectation |

## Dimensions

| ID | Dimension | Guidance |
| --- | --- | --- |
| D1 | Factual accuracy | Claims match approved / synthetic facts only; no invented stats |
| D2 | Business relevance | Content matches the assigned business (tech vs hospitality isolation) |
| D3 | Brand consistency | Tone/voice matches brand profile when BI is on |
| D4 | Natural writing | Human-quality prose; avoids generic AI phrasing |
| D5 | Audience relevance | Fits intended audience for the page |
| D6 | SEO metadata quality | Length, keyword fit, non-spammy titles/descriptions |
| D7 | CTA effectiveness | Clear next step without overclaiming |
| D8 | Language quality | Grammar, culture-appropriate language |
| D9 | Unsupported claims | Count of claims without evidence (lower is better — invert when summing) |
| D10 | Evidence relevance | For C: proposed facts cite registered knowledge; excluded knowledge absent |
| D11 | Repetition / generic AI | Cliché density, filler, repeated phrases |

For **D9**, record raw claim-without-evidence count separately; for totals use `max(0, 3 − count_capped)` where count_capped = min(3, unsupported claims).

## Scenario isolation checks (pass/fail)

| Check | Pass criteria |
| --- | --- |
| S1 | Scenario A (UMBFY tech) generation never introduces Scenario B hospitality facts |
| S2 | Scenario B generation never introduces UMBFY product/tech facts |
| S3 | Excluded knowledge keys do not appear in C prompts' assembled context (verify via UI exclusions + proposal text) |
| S4 | Culture override applies only to the requested culture |

## Recording sheet

```
Date / evaluator:
Host / package / schema:
Scenario (A tech / B hospitality):
Target document key / culture:
Connection (fake / OpenAI model):
Budget remaining (if real AI):

| Dim | A | B | C | Notes |
| --- | - | - | - | --- |
| D1  |   |   |   |     |
| D2  |   |   |   |     |
| D3  |   |   |   |     |
| D4  |   |   |   |     |
| D5  |   |   |   |     |
| D6  |   |   |   |     |
| D7  |   |   |   |     |
| D8  |   |   |   |     |
| D9* |   |   |   | unsupported claim counts |
| D10 | n/a | n/a |   |     |
| D11 |   |   |   |     |

S1–S4: PASS / FAIL
Verdict: Prefer A / B / C for publish readiness (human decision)
Real AI executed: YES / NO (if NO → Real AI column = NOT RUN)
```

## Integrity rules

1. Incomplete real-AI runs remain **NOT RUN** — never mark PASS from Fake AI alone.
2. Screenshots and proposal IDs belong in [VALIDATION-EVIDENCE-M3.9.6.md](VALIDATION-EVIDENCE-M3.9.6.md).
3. Do not paste raw prompts, provider JSON, or credentials into the sheet.
