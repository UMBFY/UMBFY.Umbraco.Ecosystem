export type SettingsTab = "mappings" | "security" | "diagnostics";

const SETTINGS_TABS: readonly SettingsTab[] = ["mappings", "security", "diagnostics"];

/** Resolve onboarding/deep-link `?tab=` to a Settings tab. Unknown values are ignored. */
export function parseSettingsTabFromSearch(search: string): SettingsTab | undefined {
  const raw = new URLSearchParams(search.startsWith("?") ? search : `?${search}`).get("tab");
  const tab = (raw ?? "").trim().toLowerCase();
  return (SETTINGS_TABS as readonly string[]).includes(tab) ? (tab as SettingsTab) : undefined;
}

/** AI connections were a Settings tab before they got their own page. Old links and bookmarks still ask for it. */
export const asksForAiConnections = (search: string) => new URLSearchParams(search).get("tab")?.trim().toLowerCase() === "ai";
