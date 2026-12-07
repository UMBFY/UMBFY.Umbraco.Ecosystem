/** Shared helpers for Content / Button / Section Style Pickers (THEME-R05 / R07). */

export interface StylePickerOption {
  id: string;
  name: string;
  description?: string;
  isDefault?: boolean;
  missing?: boolean;
}

export function stylePickerSummary(
  mode: "inherit" | "preset" | "custom" | string | undefined,
  styleId: string | undefined,
  options: StylePickerOption[],
  inheritLabel = "Theme default",
): string {
  if (!mode || mode === "inherit" || !styleId) return inheritLabel;
  const match = options.find((o) => o.id === styleId);
  if (!match) return `Missing style (${styleId})`;
  return match.isDefault ? `${match.name} (default)` : match.name;
}

export function withInheritOption(
  options: StylePickerOption[],
  inheritId = "",
  inheritName = "Theme default",
): StylePickerOption[] {
  return [{ id: inheritId, name: inheritName, isDefault: true, description: "Follows the theme default style" }, ...options];
}
