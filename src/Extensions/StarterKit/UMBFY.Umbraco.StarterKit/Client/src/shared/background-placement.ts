/**
 * Shared background placement control (Phase C): fit + 3×3 anchor pad.
 * Used by Background Editor; Theme Chrome can reuse the same helpers.
 */

export type BackgroundFit = "cover" | "contain";

/** Nine-cell anchors as CSS object-position / background-position keywords. */
export const PLACEMENT_ANCHORS: ReadonlyArray<{ id: string; label: string }> = [
  { id: "top left", label: "Top left" },
  { id: "top center", label: "Top" },
  { id: "top right", label: "Top right" },
  { id: "center left", label: "Left" },
  { id: "center", label: "Centre" },
  { id: "center right", label: "Right" },
  { id: "bottom left", label: "Bottom left" },
  { id: "bottom center", label: "Bottom" },
  { id: "bottom right", label: "Bottom right" },
];

const LEGACY: Record<string, string> = {
  "": "center",
  top: "top center",
  bottom: "bottom center",
  left: "center left",
  right: "center right",
  center: "center",
};

/** Maps legacy single-edge values and empty to a 3×3 anchor id. */
export function normalizePlacement(value: string | null | undefined): string {
  const raw = (value ?? "").trim().toLowerCase();
  if (!raw) return "center";
  if (LEGACY[raw]) return LEGACY[raw];
  if (PLACEMENT_ANCHORS.some((a) => a.id === raw)) return raw;
  return "center";
}

/** Fit label for editors. */
export function fitLabel(fit: string | null | undefined): string {
  if (fit === "auto") return "Natural size";
  return fit === "contain" ? "Show whole image" : "Fill area (crop)";
}
