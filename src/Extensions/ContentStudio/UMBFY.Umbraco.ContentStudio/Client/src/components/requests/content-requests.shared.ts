import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ContentStudioAuthConfig } from "../../api/content-studio-http.js";
import type { ContentRequestItem, ContentRequestState, ContentRequestView } from "../../api/content-studio-requests.api.js";

export const REQUEST_STATE_TERMS: Record<ContentRequestState, string> = {
  waiting: "contentStudio_requestStateWaiting",
  working: "contentStudio_requestStateWorking",
  ready: "contentStudio_requestStateReady",
  applied: "contentStudio_requestStateApplied",
  closed: "contentStudio_requestStateClosed",
  failed: "contentStudio_requestStateFailed",
  cancelled: "contentStudio_requestStateCancelled",
};

const changes = new EventTarget();

/** Tells every open list and the icon in the header that requests were added, reviewed or cancelled. */
export function announceRequestChange(): void {
  changes.dispatchEvent(new Event("change"));
}

export function onRequestChange(listener: () => void): () => void {
  changes.addEventListener("change", listener);
  return () => changes.removeEventListener("change", listener);
}

export const isOpenRequest = (request: ContentRequestView): boolean =>
  request.state === "waiting" || request.state === "working";

export const isEndedRequest = (request: ContentRequestView): boolean =>
  request.state === "ready" || request.state === "failed";

/** The requests that ended since the last look. Work that was never seen open is not news. */
export function endedSince(before: readonly ContentRequestView[], now: readonly ContentRequestView[]): ContentRequestView[] {
  const open = new Set(before.filter(isOpenRequest).map((r) => r.jobId));
  return now.filter((r) => open.has(r.jobId) && isEndedRequest(r));
}

export type DocumentTab = "requests" | "write" | "check";

export function documentTabFromHash(hash: string): DocumentTab {
  const name = hash.replace(/^#/, "");
  return name === "write" || name === "check" ? name : "requests";
}

/** The language that is open in the page editor, or nothing for a page that has no languages. */
export function openCulture(path: string): string {
  const variant = /\/workspace\/document\/edit\/[^/]+\/([^/?#]+)/.exec(path)?.[1];
  // Two languages side by side are written as "en-US_&_da-DK", and a segment follows an underscore.
  const culture = variant ? decodeURIComponent(variant).split("_")[0] : "";
  return culture === "invariant" || culture === "view" ? "" : culture;
}

const groupBy = <T>(items: readonly T[], key: (item: T) => string): [string, T[]][] => {
  const groups = new Map<string, T[]>();
  for (const item of items) groups.set(key(item), [...(groups.get(key(item)) ?? []), item]);
  return [...groups];
};

/** A page once with its languages, and a reason once with its pages. */
export function summarize(items: readonly ContentRequestItem[], language: (culture: string) => string) {
  const byPage = (list: readonly ContentRequestItem[]) =>
    groupBy(list, (i) => i.contentKey).map(([, group]) => ({
      name: group[0].pageName,
      languages: group.map((i) => language(i.culture)).filter(Boolean).join(", "),
    }));
  return {
    included: byPage(items.filter((i) => !i.skippedReason)),
    skipped: groupBy(items.filter((i) => i.skippedReason), (i) => i.skippedReason ?? "").map(([reason, group]) => ({
      reason,
      pages: byPage(group).map((p) => (p.languages ? `${p.name} (${p.languages})` : p.name)).join(", "),
    })),
  };
}

/** "Danish (Denmark)" for "da-DK", in the language of the person who reads it. */
export function languageName(culture: string, readerLanguage: string): string {
  try {
    return culture ? (new Intl.DisplayNames([readerLanguage], { type: "language", languageDisplay: "standard" }).of(culture) ?? culture) : "";
  } catch {
    return culture;
  }
}

/** The auth context is kept, because it cannot be found any more once the element has left the page. */
export function requestAuth(host: UmbLitElement): () => Promise<ContentStudioAuthConfig> {
  let config: ContentStudioAuthConfig | undefined;
  return async () => {
    if (config) return config;
    const auth = await host.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    config = { token: () => auth.getLatestToken(), credentials: "include" };
    return config;
  };
}
