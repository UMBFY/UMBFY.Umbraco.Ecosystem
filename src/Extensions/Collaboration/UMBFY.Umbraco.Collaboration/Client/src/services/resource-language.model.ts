import type { ResourceKind } from "./discussions-api.js";

/** Server-provided saved and permitted variants. A variant document can have no accessible language. */
export interface ResourceLanguages {
  isVariant: boolean;
  cultures: string[];
}

/** undefined means a choice is required/unavailable; null is only for invariant content or media. */
export function selectResourceCulture(languages: ResourceLanguages, preferred?: string | null): string | null | undefined {
  if (!languages.isVariant) return null;
  if (preferred) return languages.cultures.find(c => c.toLowerCase() === preferred.toLowerCase());
  return languages.cultures.length === 1 ? languages.cultures[0] : undefined;
}

export function isResourceCultureReady(languages?: ResourceLanguages, culture?: string | null): boolean {
  if (!languages) return false;
  return languages.isVariant ? typeof culture === "string" && languages.cultures.includes(culture) : culture === null;
}

export function resourceCultureQuery(culture?: string | null): string {
  return culture ? new URLSearchParams({ resourceCulture: culture }).toString() : "";
}

/** The native document editor route is only a default hint; the server validates the saved culture. */
export function workspaceCulture(path: string, kind: ResourceKind, key: string): string | undefined {
  const segments = path.split("/");
  const index = segments.findIndex((value, i) => value === "workspace" && segments[i + 1] === "document" && segments[i + 2] === "edit");
  if (kind !== "content" || index < 0 || segments[index + 3]?.toLowerCase() !== key.toLowerCase() || segments[index + 5] !== "view") return undefined;
  try {
    const value = decodeURIComponent(segments[index + 4] ?? "");
    return value && value !== "invariant" ? value : undefined;
  } catch { return undefined; }
}

/** Labels retain the culture code, even when the browser cannot display a language name. */
export function languageOptionLabel(culture: string): string {
  try {
    const name = new Intl.DisplayNames(undefined, { type: "language" }).of(culture);
    return name && name !== culture ? name + " (" + culture + ")" : culture;
  } catch { return culture; }
}
