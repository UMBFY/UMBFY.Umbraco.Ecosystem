# Content requests

A person asks for work on a page, goes on with something else, and gets a message when there is a result to review.

## For editors

1. Open the menu of a page and choose **Ask Content Studio**, or open the **Content Studio** tab of the page.
2. Choose **Improve the text** or **Translate**. Tick **Also the pages below this page** for a whole part of the site, and
   **Do this first** when it is urgent.
3. **Check what will be done** lists the pages, what is left out and why, where the text is sent, and the expected use.
   Nothing is sent to the AI service yet.
4. **Start** puts the work in the queue. The icon in the header shows how many results wait for you, and a message with a
   **Review** button appears when work ends.
5. Accepted text is saved as a draft. Nothing is published.

## Rules

| Subject | Rule |
| --- | --- |
| Jobs | One for each page and language, at most 25 for each request. The daily and queue limits are checked for all of them before the first one starts. |
| Order | Highest priority first, then oldest first: "Do this first" (20), work somebody waits for on the screen (10), other requests (0). Running work is not interrupted. |
| Long queues | There is no ageing: normal requests wait as long as there is more urgent work. The daily limit for each person bounds this. |
| Skipped | Pages the person may not edit, pages without languages (translation), page types without linked text fields (improvement), work that is in the queue already, and translations that wait for review while the page has not changed. |
| Hidden | Pages below the chosen page that the person may not open are left out without mention. |
| Confirmation | Signed, for 15 minutes, for one person and exactly the pages, connection and estimates that were shown. If one of them changes, nothing starts. |
| Repeated click | The same request starts once. |
| Messages | Only for the person's own background requests. A message appears while the backoffice is open; the number in the header is still there after a reload or on another computer. There is no email. |

## Design

- `Requests/ContentRequestService` only chooses the pages. Permission, language, consent, content and cost rules stay in
  the services that owned them already (`GenerationWorkspaceService`, `GenerationJobService`, `TranslationService`), and the
  job checks them again when it runs.
- `Requests/ContentRequestPages` uses `IEntityService` for ids only. `IDocumentEntitySlim` differs between Umbraco 17 and 18,
  and one build serves both.
- `priority` is an additive column with a default, so jobs from before the upgrade keep their place. An older version of the
  package ignores it.
- The client asks the server every 10 seconds, only while the person has unfinished background work and the window is
  visible. Otherwise it looks once at start, after a change, and when the window is opened again.

## API

`umbfy/content-studio/requests`: `GET` (own latest requests, or all for `?contentKey=`), `POST preview`, `POST` to start.
Cancel with `ai/jobs/{id}/cancel`. Review with the proposal and translation endpoints; `translations/{id}/reject` closes a
translation.
