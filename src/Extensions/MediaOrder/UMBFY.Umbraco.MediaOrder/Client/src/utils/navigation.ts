import { UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/media";

/** Absolute backoffice path of the Media Order section views (router paths, not hash URLs). */
export const COLLECTIONS_VIEW_PATH = "section/media/view/umbfy-collections";
export const INSIGHTS_VIEW_PATH = "section/media/view/umbfy-insights";

function backofficeBase(): string {
  const base = document.querySelector("base")?.getAttribute("href") ?? "/umbraco/";
  return base.endsWith("/") ? base : `${base}/`;
}

export function navigateTo(path: string) {
  const target = path.startsWith("/") ? path : `${backofficeBase()}${path}`;
  window.history.pushState(null, "", target);
}

export function editMediaPath(mediaKey: string): string {
  return UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: mediaKey });
}

/** Opens a Collections view with a one-off filter handed over in session storage (never persisted server-side). */
const PENDING_FILTER_KEY = "umbfy.mediaOrder.pendingCollectionFilter";

export function openCollectionsWith(filter: Record<string, unknown>, label: string) {
  try {
    sessionStorage.setItem(PENDING_FILTER_KEY, JSON.stringify({ filter, label }));
  } catch {
    // Storage blocked: Collections opens with its default collection instead.
  }
  navigateTo(COLLECTIONS_VIEW_PATH);
}

export function takePendingCollectionFilter(): { filter: Record<string, unknown>; label: string } | undefined {
  try {
    const raw = sessionStorage.getItem(PENDING_FILTER_KEY);
    if (!raw) {
      return undefined;
    }
    sessionStorage.removeItem(PENDING_FILTER_KEY);
    const parsed = JSON.parse(raw) as { filter?: Record<string, unknown>; label?: string };
    return parsed.filter ? { filter: parsed.filter, label: parsed.label ?? "Browse filters" } : undefined;
  } catch {
    return undefined;
  }
}
