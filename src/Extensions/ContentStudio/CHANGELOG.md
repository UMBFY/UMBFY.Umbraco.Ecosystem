# Changelog

## Unreleased

### Next
- **Changed:** pages have the background, buttons and figures of the other pages in the UMBFY section, and the titles "Create
  page" and "Setup guide" match the navigation.
- **Changed:** Content Studio stands in the side navigation of the UMBFY section, together with the other UMBFY packages. Old
  links and bookmarks lead there. Who may use it stays the same: the Content Studio section in the user group.
- **Changed:** AI connectors and Settings are listed only for people who may open Umbraco's Settings; for others these pages
  could only say that they have no access.
- **Fixed:** ordinary Umbraco saves use a writer-first guard on SQLite to avoid the automatic-relations read-to-write lock race that interrupted the Content Studio host tests. Content Studio and Starter Kit now share the existing writer-first guard, registered once when both are installed; there is no sibling package dependency or additional SQL statement on SQL Server.
- **Changed:** Business & Brand is new. Every question says what it is for and shows an example, the seven answers that matter
  most are listed first, and everything is saved with one button. The page says whether AI uses the profile, on which websites,
  and which answers AI never gets (contact details, legal name, logos, colours, fonts and notes).
- **Added:** Business & Brand shows all steps with their state: done, not done yet, optional or needs a correction. A missing or
  wrong answer is named and is a link to its question. Every question has examples from different trades, and each step shows
  what a text looks like with and without the answers.
- **Added:** answers are checked before they are saved: email, phone and web addresses, rows without a name (these were lost
  before) and words or claims that are both wanted and forbidden.
- **Changed:** what you open from a list or table opens in a sidebar: blocks, page health, suggestions for the profile, sources,
  the form for a source, texts per language and page details. The list stays where it was.
- **Removed:** the tabs "Content Studio" and "Business Intelligence" on the start screen of Content, and "Content Mapping" and
  "Content Studio AI" on that of Settings. They only forwarded to the Content Studio section. People without that section saw
  an old dashboard there: give their user group the Content Studio section. The tab in the page editor stays for everyone.
- **Changed:** a page without a search title gets its page name as search title: when AI creates a page and no search title was
  written or accepted, and in a translation when the original has none. Search titles that a person wrote stay as they are.
- **Changed:** pages stand in the middle of a wide screen.
- **Fixed:** a profile could hold only one own text per language as knowledge; a second one ended in an error. Adding the same
  page twice now says so.
- **Fixed:** Activity shows names instead of ids for work on the business profile and for knowledge sources.
- **Changed:** a new profile asks for one name and starts with the name of the website.
- **Changed:** "Fill in with AI" is one button. AI reads the website and suggests answers, you tick what is right, and the ticked
  answers are in the profile at once. It asks for permission to send texts first when that is missing; before, the box for that
  permission did nothing and the job failed.
- **Fixed:** AI was not told which answers a profile has, and one wrong suggestion threw all others away. AI now gets the list of
  questions with what belongs in each, answers in the right language, and a suggestion that breaks a rule is left out on its own.
  What the profile already says is not suggested again, and a list that AI sends line by line is put together.
- **Fixed:** cities and regions, and the way to write for one group of customers, now reach AI. They were stored but not used.
- **Fixed:** accepting a text could empty other fields of the same page. Fields that point to another page, such as the header,
  footer, theme and site settings of the Starter Kit, lost their value, so the logo and the design disappeared. Only the
  accepted text is written now; every other value stays exactly as it was stored. Pages that were already changed must be
  repaired by hand: choose the header, footer and settings again, or go back to an earlier version in Umbraco.
- **Fixed:** a translated block keeps the layout, the settings and the choices of the original block. A text you do not accept
  no longer removes its block: the block shows the words of the original language.
- **Fixed:** a design choice that is stored as text, such as a colour or a CSS class, is not sent to AI for translation.
- **Changed:** when a page is translated again, drop-down lists, numbers and switches inside blocks follow the original. Own
  pictures, links and own texts of the translation stay.
- **Fixed:** "Write now" and "Check this page" use the language that is open in the editor. On a page with languages they
  reported empty fields.
- **Changed:** "Check this page" says in plain words what is wrong, why it matters and what to do, with a button to let AI
  write a missing search text. The most important point is on top.
- **Changed:** the list of pages AI may read shows their names, can be searched, and is closed at first.
- **Added:** plans. A website on a live address needs a plan to start work with AI; the free one is enough, after connecting the
  site in the UMBFY Hub. Local test sites need none. Features and numbers come from the plan, never from the package, and forms
  show how many new and translated pages are left. See `docs/packages/ContentStudio/LICENSING.md`.
- **Changed:** the package now has the UMBFY Commercial Software Licence. The AI connector packages stay MIT.
- **Changed:** the database gets one new table, `umbfyContentStudioPlanUse`.
- **Added:** the page "AI connectors". It shows every installed AI package with a switch, all connections, and which AI does
  what on each website. The AI tab of Settings moved there; old links still work.
- **Added:** a connection can allow several text and picture models. Every form has one "AI model" list, so each request can use
  a different service or model. Pictures have their own choice.
- **Added:** the model that continues when a limit is reached or the credit has run out. Nothing is chosen by default. The
  form names it before you start, and the request shows what was used (ADR-0031).
- **Changed:** the database gets the tables `umbfyContentStudioAiDefaults` and `umbfyContentStudioAiConnector`, and one new column
  on the connections and jobs tables. A picture job that waits during the upgrade may ask to be started again.
- **Fixed:** adding the Content Studio section at the first start no longer waits for minutes on SQLite when Umbraco writes at
  the same moment.
- **Added:** the package `UMBFY.Umbraco.ContentStudio.AI.OpenRouter`: one key for the models of many makers, free and paid. You
  only enter the key, and choose whether services that may keep content or train on it are allowed.
- **Changed:** `MaxResponseBytes` is now 4,000,000 by default, because the model list of a large gateway came close to the limit.
- **Added:** "Change models" on an AI connection lists the models of the service, with search and a filter for free and paid. A
  model is labelled free, paid, or running on your own server, with its price when the service reports one. The text model and
  the picture model are changed in one place, without a new key or consent. The setup of a connection uses the same list.
- **Changed:** the setup no longer picks the first listed model for you, because that could be one for speech or search. It
  chooses only when there is a single suitable model. Models for other work are hidden until you ask for them.
- **Fixed:** a list, such as questions and answers, could get one entry where your text gave several. Template version
  `page-content-v4`.
- **Fixed:** a page plan asked an editor to fill in a list that AI writes.
- **Changed:** an installed AI package may call the fixed address of its own service. With the OpenAI package you no longer have
  to add `api.openai.com` to `AllowedOutboundHosts`. Any other address still needs an entry. Set
  `UMBFY:ContentStudio:Ai:AllowProviderPackageHosts` to `false` to go back to the list only.
- **Fixed:** an AI account without credit is no longer asked three times, and a rejected key is named when models are listed.
- **Added:** every block can be adjusted, on the "Content Studio" tab of the block type and under Blocks. You can say what the
  block is good for, keep AI from adding it to pages, and choose for each field: AI writes it, you fill it, or never change it.
  Everything works without this. It is set once for a block type and counts for new pages, better text and translation.
- **Added:** a note for AI on a field, such as "at most six words". Without a note AI reads the help text of the field. Both are
  sent only when the AI connection may receive guidance about content types.
- **Added:** "Let AI choose" also decides what a block is good for when its names do not say so. Your own choice always wins.
- **Changed:** the database gets one new table, `umbfyContentStudioBlockSettings`. Template version `page-content-v3`.
- **Added:** blocks with a required link or page picker can be used by AI. You choose the link when you review the text: a page
  that Content Studio suggests, any other page, or a web address. AI proposes the words of the link, never the address.
- **Fixed:** page planning told AI about the first 48 blocks only. It now offers the blocks that suit your request best, at
  least one for every purpose, and the plan says which blocks were left out. Blocks that AI cannot fill no longer take a place.
- **Fixed:** the Blocks screen said that AI fills alternative texts, addresses and codes, and that you fill lists that AI
  writes. It now shows what really happens.
- **Changed:** Content Studio works out by itself which field is the heading, main text, search title and so on. Nobody has to
  link fields first, and new fields are picked up. Only unclear cases are listed under "Needs your choice". Your own choices
  always win, also "Not used". Suggestions made before the upgrade may ask to be created again, because the fields changed.
- **Added:** "Let AI choose" settles the unclear fields, for one page type or for all at once. AI sees names of types and
  fields, never content, and never changes a choice a person made. The connection must allow guidance about content types.
- **Added:** a "Content Studio" tab on every document type shows what each field is used for and who decided it.
- **Changed:** a choice made on a composition counts for every document type that uses it. It had to be repeated on each one.
- **Fixed:** changing such a field on one document type took the choice away from the composition and all its other types.
- **Added:** "Ask Content Studio" in the menu of a page, to improve the text or translate it, for one page or also the pages
  below it. The work runs in the background, one job for each page and language. "Do this first" puts a request at the front.
- **Added:** an icon in the header with the number of results to review, and a message with a "Review" button when work ends.
- **Changed:** the page editor has one "Content Studio" tab with Requests, Write now and Check this page. It replaces the
  separate "Health & SEO" and "AI Studio" tabs. Saved links that end in `/view/content-studio-health` or
  `/view/content-studio-ai-studio` no longer work; use `/view/content-studio#check` or `#write`.
- **Added:** a translation that you do not want can be closed with "Don't use this translation".
- **Changed:** waiting jobs start in order of priority. Work that somebody waits for on the screen goes before background
  requests. The database gets one new column, `priority`, on the jobs table.
- **Added:** "Improve the text" now covers every text on the page and in its blocks, also in columns, in lists inside blocks
  and in blocks inside rich text. It works for page types without linked fields and for pages without languages.
- **Added:** link words, lists with one text per line, and single blocks are translated too. They were copied before.
- **Changed:** page planning can use rows and columns, picture blocks, blocks that only hold a list, and blocks with a
  required picture. They were marked as not ready, which kept the AI from choosing them. Template version `page-plan-v4`.
- **Added:** page writing fills a Block Grid inside a block, and a list that allows several kinds of item (with the kind that
  holds the most text). Both were left to the editor.
- **Changed:** all screens share one layout and use plain words. The menu has three groups: Write, Your website and Manage.
  "Content Explorer" is now "Pages", "Component Explorer" is "Blocks" and "Proposals" is "Review". Addresses are the same.
- **Added:** Overview shows what waits for your review and how much work is in progress.
- **Changed:** Health & SEO starts with the numbers and what to fix first. Blocks says which blocks AI can fill and who fills
  each field. Technical details are folded away on both.
- **Fixed:** an upgrade failed on SQL Server when the package already had data there (`ALTER TABLE only allows columns to be
  added that can contain nulls`), so Umbraco reported a failed package migration. New required columns now get a value.
- **Fixed:** on SQLite, two things that saved at the same moment, such as the job worker and an editor who asks for a
  translation, could wait for each other for minutes and then fail.
- **Fixed:** the AI packages could not be packed or released with the release scripts, and Content Studio needs one of them.
- **Fixed:** Activity showed the first 25 jobs only. Older ones can now be opened too.
- **Fixed:** the number of pages to improve on Overview counted every language, so it differed from Health & SEO.
- **Fixed:** AI jobs running longer than one lease heartbeat (about 40 seconds by default) lost their finished result.
- **Fixed:** a node shutting down re-queued or failed running jobs that belonged to other nodes.
- **Fixed:** opening a page plan, written page, translation or picture from Proposals or Activity marked it out of date, and
  it could not be used any more. Each now opens in its own review, so you can continue unfinished work after a reload.
- **Fixed:** a page type without language or segment variants was offered with a block editor that holds a varying block.
  Umbraco cannot edit that combination. Planning now stops and names the block, before anything is sent to the AI.
- **Fixed:** blocks whose settings are all optional were reported as needing input.
- **Changed:** setup needs two things only: a website and an AI connection. Business profile, brand, knowledge and content
  mapping are optional and marked as such. Setup opens at the first unfinished step and ends at "Create your first page".
- **Changed:** the AI connection wizard has three steps instead of six: connect, model and website, consent. The connection
  is checked when you continue, and finishing turns it on. If the AI address is not allowed yet, the wizard shows the
  exact `appsettings.json` lines to add. The consent text and rules are unchanged.
- **Added:** "Create page" in the menu. The page name and brief come first, the website is chosen as the parent, and
  choices with one option are hidden.
- **Changed:** "AI Workspace" is now "Improve text". When no fields are linked for a page type it leads you to that
  screen, with the page type selected, instead of to a button that cannot be used.
- **Changed:** Overview starts with what you can do. All dropdowns share one style, and headings have one size.
- **Fixed:** accepted AI text could never be saved to a page that has languages (`ContentTypeCultureVarianceMismatch`).
- **Fixed:** cancelling the connection wizard while the connection was being saved left that connection behind.
- **Changed:** the text review shows what happened in plain words, and offers accept and reject only while they can be used.
- **Fixed:** links between Content Studio screens used addresses without `/umbraco`, which failed after a reload.
- **Fixed:** warnings in the connection wizard were hard to read, and a failed check showed only the words of the AI service.
- **Fixed:** the chosen website was not always shown in the connection wizard, and an AI connection that was on was labelled
  "Disable".
- **Changed:** validation retries now tell the model why its answer was rejected.
- **Changed:** `Ai:Jobs:RequestTimeoutSeconds` (now 110) limits one provider call and is enforced for every provider. New
  `JobTimeoutSeconds` (600) limits the whole job. `Ai:RequestTimeoutSeconds` is now 120.
- **Added:** `Ai:Jobs:MaxOutputTokens` (8192). The limit was previously derived from the timeout: 2,400 by default.
- **Added:** marketing, search and AI-answer writing rules per field; the page planner now sees block purpose and optional
  fields. Template versions move to `content-studio-generation-v3`/`-v4` and `page-plan-v3`; stored older versions keep
  their safeguards. Business-aware jobs queued before the upgrade must be regenerated.
- **Added:** Page Composer writes the page. After you approve a plan it writes each section, shows the text for review
  and creates an **unpublished** page with native Block Grid or Block List content. Works with any block types. Images,
  links, content pickers and custom editors are listed for the editor to complete.
- **Added:** the written page is checked before you create it: search text length, missing introduction, heading order,
  long paragraphs, repetition, placeholders, and numbers or links that were not in the information you supplied.
- **Added:** rewrite one section, with an optional instruction. The earlier version is retired.
- **Added:** translate a page into another language from the Content view. Only missing texts, and texts whose original
  changed, are translated unless you ask for all. Blocks, layout, pictures, links and HTML stay the same. You compare both
  languages, and accepted texts are saved as a draft.
- **Added:** pictures for the written page. For each picture field, also inside lists, you see an idea of what to show and
  matching pictures from your media library, found by name, tags and alternative text. You can also use Umbraco's own
  picker. Only media you may open is suggested or accepted. Nothing about your media is sent to the AI.
- **Changed:** alternative text fields are no longer written by the AI, which has not seen the picture. You enter the text
  when you choose the picture; the media item's own text is offered first.
- **Added:** `page-content/{id}/pictures`, and `pictures` in `create-draft`.
- **Added:** generate a picture when the media library has no match. Off until you enter an image model on the AI
  connection. Only your description is sent. The picture stays private until you approve it; then it is added to the media
  library, named as AI-generated. Unapproved pictures are deleted after 7 days.
- **Added:** `page-content/{id}/generated-pictures` endpoints. Schema version 14 adds one table for unapproved pictures.
- **Changed:** consent policy v3 (OD-20, OD-22). It adds the category `page-text`, which translation needs, and says in plain
  words what guidance is and that names of blocks and fields are sent. Administrators must consent again for every AI connection.
- **Added:** `translations` API (`preview`, start, read, `apply`).
- **Added:** `page-content` API (`estimate`, start, read, `create-draft`). Creating the page needs Umbraco's own Create
  permission on the parent page.
- **Fixed:** on Umbraco 18 the job workers started before the package tables existed and logged errors on first install.
- **Fixed:** edits to a page plan, and its approval, were not stored in the database.
- **Added:** connection settings with fixed choices show a dropdown.
- See ADR-0025 and `CONTENT-ENGINE-DESIGN.md` for the new direction. Schema is now **14**.

### 0.4.1
- **Final M4.2 review corrections:** authenticated named-page confirmations bind the actual business
  context and connection; queued plans reject changed outbound configuration. Shared job limits,
  four-eyes approval and scope-owned Page Composer requests are enforced. Pending older jobs without
  an outbound fingerprint must be regenerated. No schema change.
- **M4.2 AI Page Planning Engine (hardened):** Page Composer generates schema-valid, editable page
  plans from natural-language briefs using scoped Component Intelligence plus optional approved
  business context (`IContextIntelligenceAssembler`, consent, transmission categories, freshness
  manifests). Authoritative bounded planning catalogue (all composition properties, registrations,
  areas, spans, settings). Nested plan-graph validation (parents, cycles, depth, area ownership,
  AllowInAreas, single-block mode, mandatory server-derived unresolved requirements). Durable
  `page-plan` jobs with estimate/confirmation binding, idempotency identity, permission rechecks,
  non-retryable `AiProviderException` handling and accumulated usage. Edit requires expected
  revision and revokes prior approval. Generic apply/revert explicitly rejects page-plan proposals.
  Improve-existing remains **disabled** until authored block discovery (deferred M4.3+). Native
  document picker UI with resolved document names; estimate confirmation submits the user-confirmed
  bound (no silent re-estimate). Shared `BusinessAwareJobContextResolver` for nested page-plan BI
  manifests; live catalogue reload before retries/persistence; issued-at/expiry confirmation
  contract bound to the real planning-catalogue fingerprint. Approval never writes or publishes
  content. Schema remains **13**.

### 0.4.0
- **M4.1 Component Intelligence Engine (read-only):** Normalized catalogue of document/element
  types with preserved Document→Property→DataType→Blocks→Settings→Areas graphs (multi-grid never
  merges). Block Grid/List introspection with open/restricted/unknown area allowances, layout
  spans, Block List modes, configuration fingerprints. Scoped composition API
  (`…/component-intelligence/scoped`) validates Browse + culture; global schema catalogue remains
  installation-wide and fingerprint-cached. Multi-dimension generation readiness; purpose
  MatchStrength categories (no UI %); bounded nested dependency traversal. Native Lit/UUI
  Component Explorer with Studio website/culture/doc-type/property scope and stale-response
  protection. No AI calls, no content writes, no document-type creation, no publishing. Schema
  remains **13**. Later M4 milestones must reuse the 0.3.27 strict structured-output foundation
  (not assumed to cover every nested composition grammar).

### 0.3.27
- **Hotfix — OpenAI strict structured output:** Business-aware generation schemas now list
  `evidenceItemIds` in `required` (OpenAI strict `json_schema` rejects properties omitted from
  `required`). Adds provider-independent `StrictStructuredOutputSchema` contract checks (for M4
  reuse), OpenAI keyword compatibility preflight, non-retryable `ProviderConfiguration` failures
  on schema rejection, and output/prompt alignment for empty evidence arrays. Schema remains **13**.
- Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.3.1** (`AiProviderException` for
  non-retryable provider failures). Pair with `UMBFY.Umbraco.ContentStudio.AI.OpenAI` **0.1.1**.

### 0.3.26
- M3.10.6 Final UX, Setup Intelligence and Runtime Validation: Content Mapping suggestions with
  deterministic strength categories and bulk approval; composition-inherited mappings are not
  write-eligible until approved on the consuming type; Data Protection Setup Assistant platform
  guidance; simplified onboarding and AI Workspace clarity; current-language authorization on
  generation/proposal/apply/revert paths. Schema remains **13**.

### 0.3.25

- **M3.10.5 Unified AI Workspace, Proposals and Activity:** Replaces interim Studio destinations with
  purpose-built AI Workspace (guided content → operation → context → preflight → generate → proposal),
  unified Proposals (content AI + Business Discovery, separate mutation contracts), and Activity & Usage
  (generation jobs, discovery/knowledge activity, recorded usage only). Shared Studio website/culture
  scoping via `DestinationRequestGate`. Consent authoritative match fails closed when destination host
  is missing. Package **0.3.25**; schema remains **13**.

### 0.3.24

- **M3.10.4 Simplified AI connections & security setup:** Studio Settings AI Connections dashboard with
  provider discovery, connection readiness, website scope, verification timestamps and permission-aware actions.
  Native multi-step connection wizard (provider → credentials → verify/models → scope → consent → review). OpenAI
  uses the official endpoint with a single masked API key (org/project under advanced). Dual authentication:
  customer-owned API keys operational; Sign in with ChatGPT remains informational until official commercial
  approval **and** an implemented OAuth adapter (foundation/advertise flags alone never enable account login).
  Connections are created disabled and enabled only after successful verification and Finish. Live Studio
  selection guards reject stale async wizard mutations while connection website scope stays independently
  editable.   Create ownership is claimed immediately; cancel/stale cleanup deletes pending connections
  (credentials included) without duplicate requests. Finish enablement cannot race with cancel — late enables
  reconcile by revision; cancelled creates are cleaned up and existing connections are never deleted.
  Security-sensitive edits of enabled connections disable first and never claim credential rollback.
  Intentionally disabled connections stay disabled unless enablement is explicit. Consent invalidates on
  scope/destination/auth/category/policy changes (category edits clear acknowledgement). Data Protection
  readiness explains attestation vs canary and never toggles `DurableKeyRingAttested` from the UI. Reuses
  existing credential storage, consent, preflight and OAuth foundation.
- Package **0.3.24**; schema remains **13**.

### 0.3.23

- **M3.10.3 Guided onboarding:** Deterministic Studio readiness evaluation (Ready / Incomplete / Optional /
  Blocked / Unauthorized / Unavailable / Loading) derived from persisted configuration — failed API loads are never
  treated as missing setup, and progress is completed/applicable required checks only (no invented percentages).
  Guided Setup destination with resumable steps (website & languages, business profile, brand, AI connection,
  knowledge, semantic mappings, summary). Overview entry points: welcome/Get Started, Resume Setup, Review Setup.
  Session presentation state only (no schema migration). Multi-site/culture aware; unresolved culture fails closed.
  Permission-aware actions; no ChatGPT login, no connection redesign, no translation, no auto generation/publish.
- **M3.10.3 readiness corrections:** `coreComplete` requires every mandatory check Ready (unavailable/unauthorized/
  loading never yield 100%). AI connection/consent reuse eligible-connection predicates (Available + credentials +
  matched consent). Profile create/assign captures website/generation before async work. Real write-eligible mapping
  counts and scoped knowledge source filters; consent/mappings permissions from authorization responses.
- **M3.10.3 final readiness corrections:** Business-profile Ready requires an **Active** assignment (Draft needs
  explicit activation; Archived blocked). Mapping readiness evaluates inventory document types for the selected
  website/culture (bounded; not `schema.documentTypes[0]`). Consent covers required operation categories across any
  operational eligible connection. Website switches without saved session reset wizard presentation. Configuration vs
  operational AI readiness remain distinct.
- **M3.10.3 activation scope safety:** Draft Activate captures website/culture/generation/profile/revision before the
  confirm modal and refuses stale website switches, reassignment or revision changes. Unknown profile lifecycle status
  never defaults to Active; partial vs complete mapping evaluation stays distinct; invalid saved steps reset to
  Website & languages.
- **PR #418 carry-forward:** Profile-shared knowledge edits preserve original empty site and original culture
  independently; website-shared (empty culture) still keeps empty culture. Scoped inventory filter verified on SQLite.
- Package **0.3.23**; schema remains **13**.

### 0.3.22

- **M3.10.2 Dashboard consolidation:** Purpose-built Studio destinations for Content Explorer, Health & SEO,
  Knowledge and Settings. Business & Brand is refactored into focused sections (overview, information, offerings,
  audiences, brand identity, tone, culture overrides, discovery) with knowledge moved to its own destination.
  AI Workspace / Proposals / Activity remain interim hosts until M3.10.5. Shared Studio website/culture context
  scopes API calls; permission-aware legacy dashboards and document workspace views are preserved. Schema remains
  **13**.
- **M3.10.2 destination scope/lifecycle corrections:** Destinations clear previous site/culture results immediately,
  fail closed when website discovery is missing (no silent unscoped inventory), and own request sequence via
  `DestinationRequestGate` so only the latest search/filter/pagination/retry updates UI. Document Health/AI Studio
  hrefs resolve invariant vs authorized culture variants (no hard-coded invariant). Knowledge filters by selected
  website + culture (shared profile vs website-specific; no cross-site leakage). Health sideload matches the current
  inventory page with an honest unavailable state. Frontend Vitest expanded beyond the prior **115** baseline.
- **M3.10.2 knowledge scope/pagination corrections:** Knowledge sources+inventory load race-safe (commit only when
  current; both completion orders covered). Optional `siteRootKey`/`culture`/`cultureScoped` on knowledge inventory
  apply scope before pagination with accurate totals (legacy profile-wide when omitted). Unresolved culture selection
  fails closed (no silent all-culture broaden) for knowledge and document workspace routing. Scope changes clear
  jobs/details/forms; website-shared edits keep empty culture and original site binding.
- Package **0.3.22**.

### 0.3.21

- **M3.10.1 Unified Studio foundation:** Dedicated top-level Content Studio backoffice section with grouped
  sidebar navigation (Workspace / Intelligence / Management), shared Studio context (authorized website + culture,
  AI readiness, business profile assignment, capabilities), consolidated Overview using real API responses, and a
  migration bridge that redirects legacy Content/Settings dashboards into Studio routes. Document workspace Health &
  SEO / AI Studio views remain. No new backend engines, schema migrations, Umbraco.AI, or M4 features.
- **M3.10.1 corrections:** Website discovery uses native Management document tree roots (independent of business
  profiles); profiles only enrich. Legacy dashboards redirect only when the user has the Content Studio section,
  otherwise keep existing screens. Studio context separates refresh vs scope cancellation; failed API loads are
  distinct from empty installs. Frontend regression coverage restored/expanded.
- **M3.10.1 Studio context lifecycle:** Culture changes during an in-flight website refresh no longer leave
  `loading` stuck or allow stale bootstrap results to overwrite the latest authorized selection. Scoped work uses one
  shared `AbortSignal` per generation. Failed business-profile / capabilities / AI connection loads are flagged
  separately from empty configuration so Overview does not show misleading setup tips. Vitest **115**.
- Package **0.3.21**; schema remains **13**.

### 0.3.20

- **Draft apply culture coerce:** `UmbracoContentStudioDraftWriter` clears property cultures and supplies the
  invariant `VariantModel` when the target document type does not vary by culture. Prevents
  `ContentTypeCultureVarianceMismatch` when generation jobs carry a website default culture (e.g. `en-US`)
  against invariant Starter Kit pages. Dedicated unit coverage for invariant types, culture-variant documents,
  invariant properties on variant documents, existing variants, segmented properties, and revert-shaped models.
- **Invariant property read fallback:** `UmbracoGenerationContentReader` falls back to invariant `GetValue()` when a
  culture-scoped read returns null, so knowledge extraction and generation see Block Grid / SEO text on invariant
  Starter Kit documents even when the job/source culture is `en-US`. Complex editor values prefer stored edited JSON
  (or camelCase serialization) so Block Grid `contentData` remains parseable.
- **Umbraco 15+ Block Grid `values` array:** `BlockKnowledgePropertyExtractor` walks `contentData[].values[{alias,value}]`
  and unwraps rich-text `{ markup }` objects; `RichTextKnowledgePropertyExtractor` accepts the same markup JSON.
- **Partial revert preserves conflicted live values:** `ProposalRevertService` re-asserts conflicted property live
  values on the draft update so Umbraco partial writes do not clear human edits during `PartialSuccess` revert.
- **Draft writer complete-value merge:** `UmbracoContentStudioDraftWriter` merges live property values (and culture
  variant names) before `IContentEditingService.UpdateAsync`, because that API treats `Properties` as authoritative.
  Apply/revert patches therefore preserve unrelated SEO/nav/heading/rich-text/Block Grid/other-culture fields.
- **Property variance key normalization:** Incoming culture/segment codes are cleared when the property (or document)
  does not vary by that dimension, then merged/deduplicated so `ContentUpdateModel.Properties` never carries duplicate
  alias/culture/segment rows (invariant docs with culture-coded patches; invariant props on culture-variant docs).
- **Block Grid culture/segment isolation:** `BlockKnowledgePropertyExtractor` uses `PropertyCapability.Variations`
  so culture-variant nested properties never emit both invariant and culture-coded values, and invariant nested
  properties ignore culture-coded `values[]` entries. `UmbracoGenerationContentReader` reads by `PropertyType.Variations`
  (no cross-language fallback).

- **M3.9.5 business-aware generation (context intelligence):** Optional `includeBusinessContext` on generation jobs
  with Active site-assigned business profiles and `business-knowledge-text` consent. Deterministic knowledge selection,
  bounded untrusted segments (`business-facts`, `brand-guidelines`, `knowledge:…`), manifest in `jobContextJson`,
  `content-studio-generation-v2` prompts, execution-time auth/freshness fences, and `POST …/ai/workspace/context-preflight`.
  AI Studio exposes generation objectives and business-context summary. Schema remains **13**; ADR-0024 preserved (no Umbraco.AI).

- **M3.9.4 security/reliability hardening:** CamelCase `jobContextJson` round-trip; execution-time authorization
  guard (requester, browse, culture, knowledge source revalidation, `business-knowledge-text` consent category);
  output validation against transmitted evidence bundle only; scoped profile snippets (no full document JSON);
  freshness fences (fingerprints, manual revisions, source revisions); apply via `IBusinessProfileService` with
  culture overrides and `PartiallyApplied` bookkeeping; controlled failure codes (no raw provider output persisted).
  Existing transmission consents that omit `business-knowledge-text` must be re-granted before discovery jobs run.
- **M3.9.4:** AI-assisted business discovery — structured suggestions from authorized knowledge sources into
  separate `BizDiscoveryProposal` / `BizDiscoveryItem` tables (not content proposals). Generation jobs with
  `jobType=business-discovery`, bounded `jobContextJson`, `DispatchingGenerationJobExecutor`, consent category
  `business-knowledge-text`, Management API under `…/business-profiles/{profileId}/discovery`, schema `11`
  (`content-studio-business-discovery-v1`). BI **AI Discovery** tab with focused Lit components under
  `Client/src/components/discovery/` (scopes, knowledge, connection, preflight/consent, progress, review, apply).
  Capabilities expose `canRunBusinessDiscovery` / `canReviewBusinessSuggestions` (fail-closed). Package `0.3.17`.

- **Business discovery apply lifecycle** (schema `13` / `0.3.19`): atomic proposal fence plus apply operation insert, staged apply-item outcomes with `expectedValue`, verifying reconciliation without duplicate profile writes, lease-based abandoned-apply recovery, and idempotency isolation.
- **Business discovery apply consistency** (schema `12` / `0.3.18`): durable `umbfyContentStudioBizDiscoveryApply` operations with per-document outcomes, proposal `Applying` fence, culture partial overrides, reconciliation endpoint, and executor knowledge-freshness guards before provider retry and proposal persist.
  No M3.9.5 context builder; no Umbraco.AI; OD-19 remains Proposed.
- **M3.9.3:** Deterministic website knowledge extraction — permission-aware plain-text extraction from registered
  content knowledge sources into `KnowledgeItem` rows (ShortText / LongText / RichText / MultiUrlPicker / BlockGrid /
  BlockList). Lease-based `KnowledgeExtractionJob` worker (separate from AI generation jobs). Discover / preflight /
  start / cancel / inventory / source-detail / reextract / delete-items Management APIs under `…/business-profiles`.
  BI Knowledge tab UX: native website/content pickers, language select, discover preview, extract/re-extract with
  progress polling, searchable inventory and evidence details; Knowledge panel extracted into
  `content-studio-bi-knowledge` while Business/Brand dirty tracking stays in the shell. Schema version `10`
  (`content-studio-knowledge-extraction-v1`); package `0.3.16`. Proposed OD-19 retention defaults (90 days) with
  separate job/item knobs (still Proposed — not silently Accepted). No AI discovery, crawl, vector DB, or content
  writes. Extracted text is never logged. Inaccessible knowledge sources always show the generic display label
  `(content inaccessible)`.
- **M3.9.3 security/release hardening:** ADR-0024 — Content Studio remains independent of Umbraco.AI (architecture
  regression test). Background extraction re-resolves the requesting user and revalidates profile lifecycle,
  website assignment, Browse, culture, content membership and published-vs-draft selection before each source write.
  Culture isolation on job targets; inventory auth-before-search/count with restricted metadata redaction; lease-
  fenced transactional item replace; controlled failure codes (no raw exception/content logging); cancellation not
  treated as extraction failure. Knowledge BI UI split into focused Lit components under `Client/src/components/knowledge/`
  (source selection, discovery/extraction panel, progress, inventory, source detail) with the shell orchestrator retained.
  Review follow-up: removed exception LogDebug/LogWarning(ex) paths; pre-commit auth revalidation; regression test that
  synthetic sensitive exception text never appears in Debug logs, persisted failures or API views.
- **M3.9.2:** Native Business Intelligence workspace UI (Content section dashboard) — Overview / Business / Brand /
  Knowledge tabs over the existing M3.9.1 Management API. Profile create uses a native Umbraco modal (no `window.prompt`);
  website/logo/knowledge content use document/media pickers with human-readable labels; culture overrides use authorized
  language selection with structured business/brand field inherit/override controls and effective-profile preview.
  Capabilities resolve fail-closed before mutation actions; independent business/brand/display-name dirty tracking keeps
  unsaved drafts across save/switch/409 conflict; profile-detail requests abort on selection change. Knowledge list
  revalidates content existence/Browse/membership/culture and redacts inaccessible sources. Package `0.3.15` (schema
  remains `9`). Also SQLite-safe defaults when upgrading existing AI connection / OAuth tables through M3.8 column
  expansions (NOT NULL ADD COLUMN). ChatGPT advertising remains disabled.
- **M3.9.1:** Business & brand intelligence foundations — structured `BusinessDocument` / `BrandDocument` profiles,
  website-root assignment (one active profile per site), culture overrides with inheritance, knowledge-source
  registration stub (no extraction), optimistic revisions + audit, named OD-18 permissions, management API under
  `…/business-profiles`, schema version `9`, package `0.3.14`. OD-17/OD-18 and ADR-0029. Security/lifecycle hardenings:
  View vs Manage endpoint policies; unassigned profiles Settings-only; cross-site assignment filtering; website-root
  validation; assignment revision fencing; Draft/Active/Archived (archive clears assignments, no silent reactivate);
  culture normalization against configured languages; logo media existence + Browse checks; knowledge-source Browse on
  original and destination scopes with content membership validation; user-group language permissions on culture and
  knowledge operations; assignment id preserved with atomic revision bump; archive clears all assignments and assign
  refuses archived profiles in-store. No BI workspace UI, website extraction, AI discovery or generation-context wiring
  yet. ChatGPT advertising remains disabled.
- **M3.8 PR B (security):** OAuth foundation hardening — cryptographic OIDC ID token validation (JWKS/discovery via guarded
  egress), server-side `OAuthProviders` registration (no browser-supplied endpoints/issuer/client), default
  `PlanUsageAuthorized: false` after token exchange, personal-connection ownership on consume/CRUD/resolve, refresh
  leasing before provider refresh (re-read credentials under lease fence; lease clear/commit fenced by owner),
  monotonic OAuth token revision on reauthorization, reauth binding (mode/provider/site/owner/revisions/registration),
  generic connection updates cannot substitute OAuth client/token endpoints, and schema version `8`
  (reauthorization fencing columns on OAuth transactions).
- **M3.8 PR B:** Provider-independent OAuth foundation — PKCE transactions, OAuth credential material (Data Protection),
  `IAiOAuthAuthorizationService`, management endpoints gated by `OAuthFoundationEnabled` (Settings OAuth advertising
  remains disabled). Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.3.0**.
- **M3.8 PR A (docs):** Sign in with ChatGPT feasibility under **BYOAI** (customer-owned API key and ChatGPT account;
  prefer direct install↔provider auth; optional callback broker only if OpenAI requires it). OD-15/OD-16 and draft
  ADR-0028. No OAuth login UI and no ChatGPT authentication implementation in this entry.

## 0.3.12

UI polish for AI Studio / proposal review native UUI. Not yet published to NuGet.

- AI Studio, proposal review, preflight and apply-confirm modals use `uui-box`, `uui-form-layout-item`,
  `uui-select` / `uui-input` / `uui-textarea` / `uui-toggle`, `uui-radio-group`, and `uui-tag` so the
  backoffice matches Umbraco patterns (no raw form controls).
- Dashboard tab chrome uses `uui-tab-group` / `uui-tab`; proposal and job filters use `uui-select`.
- Overview and health analysis numbers render as individual metric cards with tone accents and score bars.
- AI Studio property picker uses Include/Skip toggle cards (explicit true/false) instead of checkboxes.
- Keeps existing behaviour, APIs and localisation keys; adds status/tag/hint labels only where needed.

## 0.3.11

Pilot E2E unblock for draft apply/revert on Umbraco 18. Not yet published to NuGet.

- **Draft apply Variants:** `UmbracoContentStudioDraftWriter` now supplies the required invariant (or culture)
  `VariantModel` name entry on `ContentUpdateModel` before `IContentEditingService.UpdateAsync`. Omitting Variants
  caused `ContentTypeCultureVarianceMismatch` on invariant Starter Kit pages (Umbraco 17.6+/18 ContentEditingService
  contract). Apply and revert both benefit.
- **Umbraco 18 AI Studio readiness:** `UmbracoGenerationContentReader` resolves documents via `IIdKeyMap` +
  `GetById(int)` so workspace readiness no longer throws `Method not found: IContentService.GetById(Guid)` on channel 18.

## 0.3.10

M3.7B local runtime validation automation + apply bookkeeping reconcile. Not yet published to NuGet.

- **Reconcile apply bookkeeping** (D-M37-02): `POST …/ai/apply/{applyId}/reconcile-bookkeeping` under `ApplyProposals`
  completes proposal/item state when the live draft still matches recorded applied hashes. Never writes content;
  mismatch → 409 conflict. Idempotent when already Successful. Client API helper + Vitest coverage.
- Orchestrator: `scripts/Run-ContentStudio-Validation.ps1` / `.sh`; disposable SQL helpers; Playwright E2E expansion;
  multi-node harness docs. Evidence: `VALIDATION-EVIDENCE-M3.7B.md`.

## 0.3.9

M3.7 release-hardening for apply/revert recovery (BookkeepingIncomplete). Not yet published to NuGet.

- After a revert draft restore succeeds but package bookkeeping fails, best-effort link the source apply and treat any
  revert-scope claim (`Successful` / `PartialSuccess` / `BookkeepingIncomplete` / `InProgress`) as already-reverted so
  the UI and preflight do not offer a second revert. `UpdateOutcomeAsync` now persists `linkedOperationId`.
- Fault-injection coverage: apply bookkeeping incomplete remains revertible and same-scope idempotent; revert
  bookkeeping incomplete blocks a second draft restore. Still **no** shared-transaction atomicity with Umbraco content.
- Evidence: `docs/packages/ContentStudio/APPLY-REVERT-RECOVERY-M3.7.md`, `VALIDATION-EVIDENCE-M3.7.md`.

## 0.3.8

Authorised draft application and conflict-aware revert (M3.6). Not yet published to NuGet. Owner M3.6 brief 2026-12-04;
OD-10/OD-07/OD-08 Accepted. OD-11 remains **Proposed** (rule-level health refresh only). Never publish/schedule/
unpublish. See `docs/packages/ContentStudio/CONTENT-EDITING-API-M3.6.md` and `VALIDATION-EVIDENCE-M3.6.md`.

- Migration `content-studio-apply-revert-v1`: `umbfyContentStudioApply` + item rows; schema version `5`. Unique
  idempotency and `(kind, scopeKey, scopeRevision)` with sentinels (SQL Server + SQLite).
- Policies `ApplyProposals` / `RevertProposals` (Content section) layered with Browse/Update, culture/start-node and
  optional `RequireFourEyes`.
- `IProposalApplyService` / `IProposalRevertService` via `IContentEditingService.UpdateAsync` (draft only) behind
  `IContentStudioDraftWriter`. Accepted items only from persisted proposals. Idempotent apply/revert; concurrent
  claim via unique insert + conditional proposal state update. Fail-safe `BookkeepingIncomplete` when draft save
  succeeds but package bookkeeping fails. Per-field revert by applied-value hash; 180-day value retention (OD-07)
  with purge helper (hashes retained).
- Management API `umbfy/content-studio/ai/apply` (preflight, apply, outcome, history, revert availability/preflight/
  revert). Statuses 403/404/409/410.
- AI Studio / proposal review: real **Apply to draft** confirmation modal, unsaved-workspace guard, workspace reload
  after success, revert UI with retention/conflict messaging. Client 0.3.8; AI.Abstractions 0.2.0; AI.OpenAI 0.1.0.

## 0.3.7

AI Studio workspace and proposal review (M3.5). Not yet published to NuGet. Owner M3.5 brief 2026-12-04; OD-11 remains
**Proposed** (rule-level health impact only — no numeric score deltas). No apply/draft-save/revert/publish in this
slice. See `docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.5.md`.

- Proposal decision Management API: accept/reject item, accept-all eligible, reject proposal, clear decision,
  refresh-stale. Policy `ReviewProposals` (Content section) layered with Browse/Update. Optimistic concurrency on
  proposal `Revision` (HTTP 409). Persist `DecidedBy`/`DecidedUtc`/item state; transition ReadyForReview ↔
  PartiallyAccepted; Rejected when all rejected. Stale detection (content version / fingerprint / mapping revision)
  refuses accept. Audit rows for decisions. `RequireFourEyes` on `ContentStudioAiJobsOptions` (default false).
- Generation workspace APIs: readiness and plan preview (GET/POST) reusing `GenerationPlanBuilder`.
- Document workspace view **AI Studio**: readiness, operation/property/connection/brief, preflight modal, job
  polling with cancel, open proposal review. Proposal review modal: before/after text, accept/reject, no Apply.
- Dashboard tabs for pending proposals and AI job history from list APIs.
- Client 0.3.7; AI.Abstractions stays 0.2.0; AI.OpenAI stays 0.1.0.

## 0.3.6

Schema-driven AI content generation and proposal persistence (M3.4). Not yet published to NuGet. OD-01, OD-04, OD-05,
OD-06, OD-07, OD-08, OD-09, OD-10, OD-13 and OD-14 (Accepted scopes) authorise this slice; OD-02 / OD-11 / OD-12 remain
Proposed. See `docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.4.md`, `RICH-TEXT-SUBSET.md` and
`PROMPT-THREAT-MODEL.md`.

- New package migration step `content-studio-proposals-v1` (after generation jobs): proposal and proposal-item tables;
  additive `briefText` on jobs. Persistence schema version `4`.
- Production DI registers `SchemaDrivenGenerationJobExecutor` (replaces deferred executor). No Fake executor and no
  OpenAI package reference in core.
- Capability → generation plan (short/long/rich text; Valid explicit mappings for pageHeading, supportingHeading,
  mainContent, seoTitle, seoDescription, socialTitle, socialDescription), JSON Schema derivation, untrusted context
  assembly, versioned prompt template `content-studio-generation-v1`.
- Whole-output validation (parse, schema, length/mandatory, rich-text subset sanitiser). Bounded regeneration then
  `Failed(ValidationFailed)` with no proposal row.
- Atomic ReadyForReview proposal + job Complete (lease-guarded). Worker still requires ProposalId for Completed.
- Read-only Management API `umbfy/content-studio/ai/proposals` under `ViewProposals` (Content section). No apply/publish.

## 0.3.5

Durable AI generation jobs (M3.3). Not yet published to NuGet. OD-06, OD-07, OD-08 (generation verbs), OD-09, OD-10 and
OD-13 were Accepted on 2026-12-04; see `docs/packages/ContentStudio/OWNER-DECISIONS.md` and
`docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.3.md`.

- New package migration step `content-studio-generation-jobs-v1` (additive after AI connections): job, job-audit and
  usage tables. Persistence schema version `3`.
- Lease-based hosted worker with atomic claim (affected-row count), heartbeat, expired-lease recovery, cancel,
  bounded retention sweep (terminal jobs, 30 days default) and graceful shutdown. No Redis/Hangfire/RabbitMQ.
- Management API `umbfy/content-studio/ai/jobs` for estimate, submit (idempotent), get, list and cancel. Structured
  DTOs only; no credentials, prompts or raw provider responses.
- Content-section policies for GenerateContent / CreateGenerationJobs / CancelGenerationJobs / ViewGenerationJobs,
  layered with native Browse/Update on the target site and document.
- Production registers a deferred executor (fails closed with `GenerationPipelineDeferred`). Jobs are not marked
  `Completed` unless a validated proposal id is present (proposal persistence lands in M3.4). Test-only fake
  executors are not registered in production DI. No authored-content transmission and no content writes in M3.3.
- Configuration under `UMBFY:ContentStudio:Ai:Jobs` (Enabled, WorkerEnabled, poll/lease/attempt/cap/retention limits).
- Architecture approvals recorded in #396 (OD-06/07/08/09/10/13).

## 0.3.4

Secure AI provider connection management (M3.2.2B). Not yet published to NuGet. OD-01, OD-04, OD-05 and the M3.2.2
portions of OD-06, OD-07 and OD-08 were Accepted on 2026-12-04; see `docs/packages/ContentStudio/M3-2-2-GATE.md`.

- New package migration step `content-studio-ai-connections-v1` (additive; the semantic mapping step is unchanged):
  connection, protected credential, transmission consent, connection audit and key-ring canary tables. Persistence
  schema version `2`.
- Credentials are protected with ASP.NET Core Data Protection (per-credential purpose), write-only, and fail closed
  unless `UMBFY:ContentStudio:Ai:DurableKeyRingAttested` is set and the key-ring canary decrypts. See
  `docs/packages/ContentStudio/DATA-PROTECTION-RUNBOOK.md`.
- Transmission consent per connection and site, policy `content-studio-transmission-consent-v1`, invalidated on
  endpoint, authentication, credential, site scope or policy changes. Recording consent sends nothing.
- Egress policy for the named client `UMBFY.ContentStudio.AiEgress`: deployment allowlist, HTTPS only, metadata and
  link-local always blocked, private networks and loopback behind flags, connect-time DNS checks, no proxy, same-host
  redirects without credential headers, bounded responses.
- Management APIs for connections, credentials, connection tests, model discovery, consent, key-ring status and
  connection audit; new Settings-section policies for each verb.
- Settings UI (Lit/UUI): installed providers, connection list, add/edit connection sidebar modals, write-only secret
  entry, credential replace/delete, enable/disable/delete confirmations, test/model discovery when declared, transmission
  consent modal, key-ring health banner, empty/error/permission-denied states.
- Semantic mapping hardening: writes, imports and site-filtered reads now also require Browse permission on any named
  site root; import apply writes all accepted rows in one transaction and reports duplicate/conflicting rows as issues.
- No transmission of authored content. Concrete providers ship as separate NuGets (see
  `UMBFY.Umbraco.ContentStudio.AI.OpenAI` 0.1.0 / M3.2.3); this core package never references them.

## 0.3.3

M3.2.2 architecture gate + authentication contract prep. Not yet published to NuGet.

- Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.2.0** (typed credential materials; reserved OAuth/enterprise
  auth modes; discovery API advertises only implemented connection-configuration modes).
- **Does not** add credential storage, consent persistence, egress or connection Settings CRUD — blocked until OD-01,
  OD-04, OD-05 and OD-08 are Accepted (see `docs/packages/ContentStudio/M3-2-2-GATE.md`).
- Combined #390 + #391 regression: discovery, semantic mapping and health remain available with zero providers.

## 0.3.2

Persistent semantic mapping foundation (M3.1). Not yet published to NuGet.

- Package-owned persistence (SQL Server + SQLite via Umbraco `PackageMigrationPlan`) for website-scoped property
  mappings, composition/culture axes, ExplicitNone, optimistic concurrency, audit rows and versioned export/import
  with preview/validation.
- Deterministic resolution precedence wired into Content Health (`SemanticPropertyResolver` + binding fingerprints /
  drift detection / reconfirmation).
- Settings-section management policy and native Lit Settings UI for mapping CRUD, promote-suggestion, reconfirm,
  export and import preview/apply. Does not modify authored content. Scoring remains provisional.
- OD-08 / OD-09 remain Proposed; ManageMappings uses Settings section access as the interim wiring documented in code.

## 0.3.1

Modular AI provider discovery foundation (M3.2.1). Not yet published to NuGet.

- Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` for portable provider contracts (no vendor SDKs).
- DI registry discovers registered `IContentStudioAiProvider` implementations; defective/duplicate/incompatible
  providers are isolated so inventory and health keep working.
- Read-only Management API `GET …/ai/providers` and Settings dashboard listing installed providers (empty-state
  install hint). No credentials, connection tests or outbound AI calls.
- Correct package naming uses **Abstractions** (not the earlier misspelling Abstrations).

## 0.3.0

Content health and editorial SEO (M2). Not yet published to NuGet. Scoring is **provisional** (policy
`content-health-v1-provisional`) and needs owner approval before it is presented as a production capability; see
`docs/SCORING-POLICY.md`.

- Read-only health assessment engine: 12 rules across content quality, SEO readiness, accessibility & media and
  structure & trust, each with a stable id/version, severity, explanation and remediation (`docs/CONTENT-HEALTH.md`).
- Semantic property resolver with explicit / suggested / unmapped confidence; unmapped roles are reported as not
  assessed rather than failed. Utility pages (contact, thank-you, 404, …) are exempt from main-content rules.
- Scoring: weighted category scores, coverage-based insufficient-evidence handling (no score instead of a false 0 or
  100), priority and site summary.
- Management API (Content section policy, `GET` only): `…/health/summary`, `…/health`, `…/health/{key}`; the overview
  response now carries an optional `health` summary.
- Dashboard: new **Health & SEO** tab (scope, category and severity filters, findings and remediation, truncated and
  empty states); the Overview tab shows the site health summary.
- Document workspace view **Health & SEO** with a draft/published scope toggle.
- Still no content or media writes, AI providers, persistence or credentials. Assessments read configured metadata, not
  rendered pages, and make no search-ranking or accessibility-compliance claims.

## 0.2.0

Content intelligence (M1). Not yet published to NuGet.

- Schema discovery for document types, element types, compositions, property editors, cultures and Block Grid / Block List configuration.
- Property editor capability classification with explicit unsupported / unknown reasons (no serialization guessing).
- Permission-scoped, paginated content inventory (search, culture, document type and publication filters) with cancellation and scan limits.
- Read-only Management API under the Content section policy (`…/status`, `…/overview`, `…/schema`, `…/inventory`).
- Backoffice dashboard (Overview / All content / Schema) and Hub registration / diagnostics.
- No content writes, AI, credentials or Shared contract changes.

## 0.1.0

M0 package foundation. Not yet published to NuGet.

- Hub registration, status dashboard and read-only status endpoint.
