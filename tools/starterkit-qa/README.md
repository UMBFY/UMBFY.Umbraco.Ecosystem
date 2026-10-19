# StarterKit QA component lab

Renders every page block, variant, item and setting of the StarterKit with **one change per page**, then diffs each
page's `<main>` against its component baseline to find fields that do nothing. Re-run it after any component or
schema change.

Verdicts: `WORKS` (markup changed and the change is styled or scripted), `NO EFFECT` (identical to baseline),
`CLASS ONLY, NO CSS` (a class or data attribute appears that no stylesheet or script uses), `EMPTY`, `ERROR`.
A `NO EFFECT` is not automatically a bug: the value may equal the default, or need site configuration (analytics).

## Run

Needs a local Umbraco host with the StarterKit (e.g. the U18 harness), Python 3, Node with Playwright.

```bash
export QA_WORK=.qa-work            # scratch output (git-ignored)
# 1. Schema from the host database (read-only). A fresh install gives the cleanest schema.
python3 dump_schema.py path/to/Umbraco.sqlite.db
# 2. Kit: one page per case. QA_MEDIA_KEY = any image key in the host's media library (else media cases are skipped).
QA_MEDIA_KEY=<guid> python3 generate_kit.py path/to/StarterSites/Kits/qa.json [componentAlias]
# 3. Build the host with that kit embedded (local only: never commit qa.json), then import it.
QA_USER=admin@... QA_PASSWORD=... node import.mjs qa "QA" qa.test result.json
# 4. Fetch, diff, classify -> $QA_WORK/results.json
QA_HOST=qa.test:5080 QA_ORIGIN=http://127.0.0.1:5080 python3 analyse.py [--refetch]
```

Large kits can outlast the import call; the server finishes regardless, so check the pages render before step 4.

## Hero video

`hero-video-youtube.mjs` and `hero-video-vimeo.mjs` check the hero video script against fake players that speak the
providers' postMessage protocols (no network access to YouTube / Vimeo needed): the player stays hidden until it
plays, pause / play and unmute work, reduced motion keeps the poster, and without JavaScript the player shows.

```bash
QA_SITE=http://qa.test:5080 node hero-video-youtube.mjs   # prints PASS / FAIL per check
QA_SITE=http://qa.test:5080 node hero-video-vimeo.mjs
```

The fake YouTube player behaves like the real one: it starts listening a moment after load and ignores a command whose
`args` is not an array. Set `QA_START_URL` to a page with a background-video hero whose link has a start time
(`?t=76`) to also check the start time, the loop back to it and the controls' position.
