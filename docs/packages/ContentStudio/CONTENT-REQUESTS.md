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

**Improve the text** offers four choices. The first and the last read the whole page, and need no setup:

| Choice | What it covers |
| --- | --- |
| All text on the page and in its blocks | Every text a visitor reads, in Block Grid, Block List, single blocks, columns, lists inside blocks and blocks inside rich text, plus link words and lists with one text per line. |
| Search title and description | The linked fields for search. These are written even when they are still empty. |
| Text for sharing on social media | The linked fields for social media. |
| All text, in the voice of your brand | The same as the first choice. Needs an active profile under Business & Brand. |

Left as they are: the page name (it is part of the address), pictures, where links lead, settings and codes, tags, alternative
text of pictures, and fields that must match a pattern. When a page shares a text between languages, the review says so.

## Rules

| Subject | Rule |
| --- | --- |
| Jobs | One for each page and language, at most 25 for each request. The daily and queue limits are checked for all of them before the first one starts. |
| Order | Highest priority first, then oldest first: "Do this first" (20), work somebody waits for on the screen (10), other requests (0). Running work is not interrupted. |
| Long queues | There is no ageing: normal requests wait as long as there is more urgent work. The daily limit for each person bounds this. |
| Skipped | Pages the person may not edit, pages without languages (translation), page types without linked text fields (search and social texts), pages without text, work that is in the queue already, and translations that wait for review while the page has not changed. |
| Hidden | Pages below the chosen page that the person may not open are left out without mention. |
| Confirmation | Signed, for 15 minutes, for one person and exactly the pages, connection and estimates that were shown. If one of them changes, nothing starts. |
| Repeated click | The same request starts once. |
| Messages | Only for the person's own background requests. A message appears while the backoffice is open; the number in the header is still there after a reload or on another computer. There is no email. |

## Design

- `Requests/ContentRequestService` only chooses the pages. Permission, language, consent, content and cost rules stay in
  the services that owned them already (`GenerationWorkspaceService`, `GenerationJobService`, `TranslationService`), and the
  job checks them again when it runs.
- A translation changes one page in one language. Blocks keep the areas, the settings and the choices of the original; only
  words are translated. A text that is not accepted keeps the earlier translation, or shows the words of the original.
  Umbraco lists a page in a menu only when it exists in that language, so a menu is shorter until all its pages are
  translated.
- Better text for a whole page is a translation into the same language: job type `page-text`, prompt `page-text-v1`. It
  uses the same reader and writer of stored blocks (`Translation/TranslationMap`), so a text that is found can be put back
  and the structure, other languages and links cannot change. Only the server can start it, through a content request.
- The brand profile and knowledge are chosen when the work is asked for and checked again before every AI call
  (`Translation/PageTextBusinessContext`). When they changed, the job fails and asks for a new request.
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
