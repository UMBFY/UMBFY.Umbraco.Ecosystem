import type { HubAttentionItem } from "../api/dashboard.js";

/** Sent by the header app when the dashboard is already open, so it shows the package without a reload. */
export const UMBFY_HUB_OPEN_PACKAGE_EVENT = "umbfy-hub:open-package";

/** The header app's own storage: which notifications this browser has already been shown. */
export const HEADER_SEEN_STORAGE_KEY = "umbfy.hub.headerApp.seen.v1";
const MAX_SEEN = 200;

/**
 * Identifies a notification by what it says, not only by its kind: a new version of the same package gives a new
 * title and detail, so it counts as new again after the previous one was seen.
 */
export function notificationKey(item: HubAttentionItem): string {
  return `${item.id}|${item.title}|${item.detail}`;
}

/** Only these make the badge count: an invitation to connect the account is listed, never counted. */
export function countsTowardBadge(item: HubAttentionItem): boolean {
  return item.tone === "danger" || item.tone === "warning";
}

export interface HeaderAppState {
  /** Notifications that need a person and have not been shown in this browser yet. */
  unseen: number;
  /** Anything critical (an error, a security or critical update), seen or not. */
  hasDanger: boolean;
  /** Everything that counts toward the badge, seen or not. */
  attention: number;
}

export function headerAppState(items: HubAttentionItem[], seen: ReadonlySet<string>): HeaderAppState {
  const counted = items.filter(countsTowardBadge);
  return {
    unseen: counted.filter((item) => !seen.has(notificationKey(item))).length,
    hasDanger: counted.some((item) => item.tone === "danger"),
    attention: counted.length,
  };
}

/** The badge text: nothing at zero, then the number, capped so it fits the round button. */
export function badgeLabel(unseen: number): string | undefined {
  if (unseen <= 0) return undefined;
  return unseen > 9 ? "9+" : String(unseen);
}

/** Where an item's link goes inside the UMBFY section, relative to the backoffice. */
export function notificationPath(item: HubAttentionItem): string {
  if (item.id.endsWith(":licence")) return "section/umbfy/view/licences";
  if (item.packageId) return `section/umbfy/view/overview?package=${encodeURIComponent(item.packageId)}`;
  return "section/umbfy/view/overview";
}

/** The button's accessible name, which says what a sighted user reads from the badge. */
export function headerAppLabel(state: HeaderAppState): string {
  if (state.attention === 0) return "UMBFY: nothing needs your attention";
  const things = `${state.attention} ${state.attention === 1 ? "thing needs" : "things need"} your attention`;
  return state.unseen > 0 ? `UMBFY: ${things}, ${state.unseen} new` : `UMBFY: ${things}`;
}

export interface SeenStore {
  read(): Set<string>;
  /** Remembers these keys, keeping only what is still listed so the store does not grow for ever. */
  write(keys: Iterable<string>): void;
}

export function localSeenStore(storage: Pick<Storage, "getItem" | "setItem"> | undefined = globalThis.localStorage): SeenStore {
  return {
    read() {
      try {
        const raw = storage?.getItem(HEADER_SEEN_STORAGE_KEY);
        const parsed: unknown = raw ? JSON.parse(raw) : [];
        return new Set(Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === "string") : []);
      } catch {
        return new Set();
      }
    },
    write(keys) {
      try {
        storage?.setItem(HEADER_SEEN_STORAGE_KEY, JSON.stringify([...keys].slice(-MAX_SEEN)));
      } catch {
        // Private mode or a full quota: the badge then simply shows again next time.
      }
    },
  };
}
