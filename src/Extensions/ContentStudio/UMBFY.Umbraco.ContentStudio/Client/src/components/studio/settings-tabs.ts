export type SettingsTab = "ai" | "mappings" | "security" | "diagnostics";

const SETTINGS_TABS: readonly SettingsTab[] = ["ai", "mappings", "security", "diagnostics"];

/** Resolve onboarding/deep-link `?tab=` to a Settings tab. Unknown values are ignored. */
export function parseSettingsTabFromSearch(search: string): SettingsTab | undefined {
  const raw = new URLSearchParams(search.startsWith("?") ? search : `?${search}`).get("tab");
  const tab = (raw ?? "").trim().toLowerCase();
  return (SETTINGS_TABS as readonly string[]).includes(tab) ? (tab as SettingsTab) : undefined;
}
