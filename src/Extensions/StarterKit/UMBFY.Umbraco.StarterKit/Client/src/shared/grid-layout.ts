import type { ResponsiveStyleValue } from "./contracts.js";

export type GridField = "columns" | "gap" | "align";
export type GridDevice = "desktop" | "tablet" | "mobile";

/** Grid Layout fields and their choices (server: BlockAppearanceMapper.ApplyGridLayout). */
export const GRID_FIELDS: Record<GridField, { label: string; options: Array<[string, string]> }> = {
  columns: { label: "Columns", options: [["1", "1"], ["2", "2"], ["3", "3"], ["4", "4"], ["5", "5"], ["6", "6"]] },
  gap: { label: "Gap", options: [["none", "None"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]] },
  align: { label: "Align items", options: [["stretch", "Same height"], ["start", "Top"], ["center", "Middle"], ["end", "Bottom"]] },
};

/** Grid fields from data type configuration ("columns,gap,align"); unknown names are ignored. */
export function gridFieldsFromConfig(raw: unknown): GridField[] {
  const list = typeof raw === "string" ? raw.split(",") : Array.isArray(raw) ? raw : [];
  return list
    .map((f) => String(f).trim().toLowerCase())
    .filter((f, i, all): f is GridField => f in GRID_FIELDS && all.indexOf(f) === i);
}

/** The value that applies on a device: its own, else the next larger device's (phone → tablet → desktop). */
export function effectiveGrid(value: ResponsiveStyleValue, device: GridDevice, field: GridField): string | undefined {
  const order: GridDevice[] = device === "mobile" ? ["mobile", "tablet", "desktop"] : device === "tablet" ? ["tablet", "desktop"] : ["desktop"];
  for (const d of order) {
    const v = d === "desktop" ? value.base?.[field] : value.responsive?.[d]?.[field];
    if (v) return v;
  }
  return undefined;
}
