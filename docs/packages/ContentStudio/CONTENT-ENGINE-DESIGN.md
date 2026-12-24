# Content engine design

Status: **Proposed**, 2026-12-23. Decision record: [ADR-0025](../../architecture/adr/0025-content-studio-any-model-content-engine.md).
Replaces milestones M4.3 to M4.8 in [M4-ARCHITECTURE.md](M4-ARCHITECTURE.md).

## Goal

An editor on any Umbraco site describes what they need, and gets content that is ready to review: right for the audience,
findable in search, quotable by AI answer tools, placed in suitable blocks, with images and translations.

**Not in scope:** creating document types, design or templates; publishing; ranking guarantees; rank tracking.

## What the editor does

1. Opens a page, or picks a parent for a new one, and writes a short brief: goal, audience, topic, call to action.
2. Sees a **content plan**: the question the page answers, key messages, SEO title and description, and sections. Each
   section shows the chosen block and the reason. Pages without a block editor get a plan for their text fields.
3. Edits the plan and starts writing. Each section appears when it is done; one failed section never loses the others.
4. Reviews content, image suggestions and quality checks. Regenerates any single section with a comment.
5. Saves a **draft**. Reverts it if needed. Publishing stays a normal Umbraco action.

## How it works

```text
brief + brand + knowledge + schema
  → plan      one AI call; short block names, server owns every key
  → write     one AI call per section, against that block's own fields
  → check     schema validation, then deterministic quality rules
  → images    match from the media library, or a described gap
  → review    proposal → approve → draft → revert
```

| Part | Decision |
| --- | --- |
| Block choice | The model gets block purpose, writable fields and allowed placement. Aliases such as `b1` replace GUIDs, which cuts tokens and removes copied-key errors |
| Block writing | A compiler turns validated section data into native Block Grid or Block List values. The server creates all keys |
| Settings | Optional settings stay empty so the block uses its defaults. Mandatory ones without a safe value are flagged |
| Custom editors | `IUmbfyContentValueAdapter` in Shared: describe the value to the model, validate it, convert it. Starter Kit registers adapters for heading, button and similar editors |
| Existing pages | Only selected blocks change. Unknown and unselected blocks are preserved byte for byte |

### How section writing works

Code: `PageContent/`. Input is an approved plan; output is one unpublished page.

1. `PageContentFieldPlanner` reads the live schema and splits each block's fields into **write** (text, rich text,
   required choices, lists with one kind of item) and **gaps** (images, links, pickers, custom editors). Text fields that
   hold configuration, such as `ctaUrl` or `cssClass`, are not written.
2. `PageContentJobExecutor` makes one AI call per section, with a strict schema of only that section's fields. Permission,
   schema, consent and business knowledge are checked before every call and before saving. Three attempts per section.
3. A failed section is reported and does not lose the others. Near the job's time limit, the remaining sections are
   reported as not written.
4. The reviewer chooses sections. Leaving one out also leaves out the sections inside it.
5. `BlockValueCompiler` builds the value in the backoffice editor's format. `IContentEditingService` validates and creates
   the page. The page key is the proposal key, so a repeated click cannot create a second page.

The page's own heading and SEO fields are written only where an administrator has mapped them under Content Mappings.

**Limits:** new pages only. Block Grid inside a block, and lists that allow several kinds of item, are left to the editor.
Umbraco does not report missing required values inside language-variant blocks on a single-language page, so the review
screen shows Content Studio's own list.

## Content quality

Two layers, because a model cannot be trusted to grade itself:

- **Playbook** (`ContentPlaybook`, shipped in this change): trusted writing rules per field for marketing, search and AI answers.
- **Checks** (`PageQualityChecker`, rules, no AI): page heading, heading order, title and description length, an
  introduction near the top, repetition, long paragraphs, placeholders, missing links, and numbers or links that are not in
  the supplied information. They run when a page is read, so new rules also cover pages already written. Only the last one
  is stored while writing, because the sources are not kept. Findings advise; they never block.
- **Not checked:** claims in words ("the best in town"), and structured data, which Content Studio cannot see.

**Rewriting one section** makes one AI call with the current text, its findings and the reviewer's instruction. The result
is a new proposal; the old one is retired in the same transaction, so only one version can become a page. A failed rewrite
changes nothing.

Clear answers, named subjects, verifiable facts and clean structure make content easier to quote. The product must not
promise a ranking or a citation.

## Translation

- Source culture → target culture, on **variant** text only. Invariant fields are listed as not translated.
- Works on Umbraco's **stored** values, so everything that is not text is copied exactly. HTML tags are replaced by numbers
  before the text is sent and put back afterwards; an answer that loses, adds or reorders one is refused.
- A few thousand characters per call, in page order. Short translated texts go along with later calls, so terms stay the
  same. Only refused texts are asked for again, and one failed text does not lose the others.
- Brand and company names from the profile stay unchanged. A changed number or name is shown to the reviewer.
- SEO fields are rewritten for how people search in that language, not translated word for word.
- The proposal stores each original text. When that text changes later, its translation is **outdated** and only that text
  is translated again. Texts changed during review cannot be saved.
- Needs permission for both languages. Block editors that do not vary by culture are reported before the job starts.
- Needs consent for the category `page-text`, which policy v2 adds (OD-20, **waiting for the owner**).
- Block grids may belong to one language or be shared by all, with languages inside the blocks. Both work.
- Not translated: `alt` and `title` attributes inside rich text, and text in custom editors.

## Images

| Step | Behaviour |
| --- | --- |
| 1. Suggest | Find matching items in the media the user may see, using name, tags and alt text |
| 2. Describe | No good match: give a description, format and focal point for a photographer, stock search or generator |
| 3. Alt text | Entered by the editor when choosing the picture; the media item's own text is offered first. The AI does not write it, because it has not seen the picture. Not built: vision, which would send pictures to the provider and so needs its own consent category |
| 4. Generate | Optional `IAiImageGenerator` capability, off until the connection has an image model. Sends only the reviewer's description and fixed rules (`brief-text` consent). Results stay in a database table for up to 7 days and enter the media library only after approval, named as AI-generated |

Pictures must not depict a real, named person or stand in for customer work, staff or products. The prompt says so, but a
model can ignore it, so the person who approves the picture checks it.

## Delivery plan

| # | Milestone | Done when |
| --- | --- | --- |
| 1 | Reliable engine, any model, playbook (**code in this change**) | Long jobs keep results; a compatible service and a local model both work in a live site |
| 2 | Real-model check | Three models each write 10 pages; results scored with the pilot rubric. **Decides whether 3 goes ahead as designed** |
| 3 | Section writing and block compiler (**plain Umbraco done; Starter Kit custom editors need adapters**) | A landing page on a plain Umbraco site and on Starter Kit is saved as a draft and renders |
| 4 | Quality checks and section regeneration (**done**) | Every check has a test page that fails it and one that passes |
| 5 | Translation (**done; consent policy v2 needs the owner**) | A Block Grid page goes from English to two languages with structure unchanged |
| 6 | Image suggestions and alt text — **done; alt text is confirmed by the editor, vision is not built** | No suggestion points to media the user cannot open |
| 7 | Image generation — **done; one picture per request, for picture places in the written page** | Unapproved images are unreachable from the public site |
| 8 | Marketplace hardening | Umbraco 17 and 18, SQL Server, two nodes, accessibility pass |

New onboarding, business discovery and account sign-in work is paused until milestone 4 ships.

## Risks

- **Quality is unproven with a real model.** Milestone 2 comes first for this reason.
- **Custom editors vary.** Marketplace sites get text and native editors from day one; others depend on adapters.
- **Cost.** One call per section costs more input tokens than one large call, but a failure only repeats one section.
