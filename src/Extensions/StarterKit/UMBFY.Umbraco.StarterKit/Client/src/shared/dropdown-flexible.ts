/**
 * Helpers for property editors that store Umbraco DropDown.Flexible values (string[] of labels).
 * Empty selection must be `undefined` (not `[]`) so the workspace clears the property the same
 * way as Umbraco's own reset/clear — empty arrays are often ignored or rebound.
 */

export function readDropdownLabel(raw: unknown): string | undefined {
  if (Array.isArray(raw)) {
    return typeof raw[0] === "string" && raw[0].length > 0 ? raw[0] : undefined;
  }
  if (typeof raw === "string" && raw.length > 0) {
    return raw.startsWith("[") ? parseFirstLabel(raw) : raw;
  }
  return undefined;
}

export function dropdownFlexibleValue(selected: string | undefined): string[] | undefined {
  return selected ? [selected] : undefined;
}

export function readConfigItems(
  config: { getValueByAlias?: <T>(alias: string) => T | undefined } | undefined,
): string[] {
  const items = config?.getValueByAlias?.<unknown>("items");
  if (!Array.isArray(items)) return [];
  return items
    .map((i) => (typeof i === "string" ? i : (i as { value?: string })?.value))
    .filter((i): i is string => typeof i === "string" && i.length > 0);
}

function parseFirstLabel(json: string): string | undefined {
  try {
    const parsed = JSON.parse(json) as unknown;
    return Array.isArray(parsed) && typeof parsed[0] === "string" && parsed[0].length > 0
      ? parsed[0]
      : undefined;
  } catch {
    return undefined;
  }
}
