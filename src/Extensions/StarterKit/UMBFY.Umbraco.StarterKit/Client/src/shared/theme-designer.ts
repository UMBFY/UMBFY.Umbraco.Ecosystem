/** Theme Designer model (mirrors ThemeRecipe on the server) and pure helpers. */

export interface RecipeColors {
  primary: string;
  secondary?: string | null;
  accent?: string | null;
  background: string;
  text?: string | null;
  dark?: string | null;
}

export interface RecipeFontFile {
  url: string;
  weight: number;
  style: "normal" | "italic";
}

export interface RecipeFont {
  id: string;
  name?: string | null;
  category?: string | null;
  files?: RecipeFontFile[] | null;
}

export interface ThemeRecipe {
  schemaVersion?: number;
  basedOn?: string | null;
  colors: RecipeColors;
  fonts: { heading: RecipeFont; body: RecipeFont; hosting: "google" | "self" };
  type: {
    baseSize: number;
    scale: "compact" | "balanced" | "dramatic";
    headingWeight: number;
    uppercaseHeadings: boolean;
    lineHeight: "tight" | "normal" | "relaxed";
    /** Schema 2 (SK-08.4.1): null/undefined inherits. */
    headingLineHeight?: "tight" | "normal" | "relaxed" | null;
    headingTracking?: "tight" | "normal" | "wide" | null;
    bodyTracking?: "normal" | "wide" | null;
    paragraphSpacing?: "compact" | "normal" | "relaxed" | null;
  };
  shape: {
    corners: "sharp" | "subtle" | "soft" | "rounded" | "extra" | "pill";
    buttons: "square" | "rounded" | "pill";
    buttonCase: "normal" | "uppercase";
    shadows: "none" | "subtle" | "strong";
    /** Schema 2 (SK-08.4.1): per-element shapes and depth; null/undefined inherits. */
    cards?: ElementCorners | null;
    images?: ElementCorners | null;
    inputs?: "sharp" | "subtle" | "soft" | "rounded" | "pill" | null;
    dropdowns?: "sharp" | "subtle" | "soft" | "rounded" | "extra" | null;
    borderWidth?: "none" | "thin" | "medium" | "thick" | null;
    cardShadow?: ShadowPreset | null;
    dropdownShadow?: ShadowPreset | null;
    headerShadow?: ShadowPreset | null;
  };
  layout: { width: "narrow" | "standard" | "wide" | "fluid"; density: "compact" | "balanced" | "airy" };
  /** Schema 2 (SK-08.4.1): spacing beyond density; null/undefined inherits. */
  spacing?: {
    unit?: "compact" | "standard" | "roomy" | null;
    section?: "compact" | "comfortable" | "spacious" | "extra" | null;
    mobile?: "same" | "reduced" | "compact" | null;
    gutter?: "tight" | "standard" | "roomy" | null;
    cardPadding?: "compact" | "comfortable" | "spacious" | null;
    gap?: "tight" | "standard" | "loose" | null;
    rhythm?: "tight" | "normal" | "relaxed" | null;
  } | null;
  /** Schema 2 (SK-08.4.1): transition speed and feel; null/undefined inherits. */
  motion?: {
    speed?: "instant" | "fast" | "normal" | "slow" | null;
    easing?: "standard" | "smooth" | "snappy" | "gentle" | null;
    hoverLift?: "none" | "subtle" | "normal" | "strong" | null;
  } | null;
  darkMode: "off" | "auto";
  overrides?: Record<string, string> | null;
  locks?: string[] | null;
}

export type ElementCorners = "sharp" | "subtle" | "soft" | "rounded" | "extra" | "pill" | "leaf";
export type ShadowPreset = "none" | "subtle" | "soft" | "elevated" | "floating" | "strong";

export type Panel = "colors" | "fonts" | "type" | "shape" | "layout" | "motion" | "advanced";

export const DEFAULT_RECIPE: ThemeRecipe = {
  schemaVersion: 2,
  colors: { primary: "#2563EB", background: "white" },
  fonts: { heading: { id: "system:sans" }, body: { id: "system:sans" }, hosting: "google" },
  type: { baseSize: 16, scale: "balanced", headingWeight: 700, uppercaseHeadings: false, lineHeight: "normal" },
  shape: { corners: "soft", buttons: "rounded", buttonCase: "normal", shadows: "subtle" },
  layout: { width: "standard", density: "balanced" },
  darkMode: "off",
};

/** Merges a stored value (object or JSON string) over the defaults, section by section. */
export function toRecipe(raw: unknown): ThemeRecipe {
  let value: unknown = raw;
  if (typeof raw === "string") {
    try {
      value = raw.trim() ? JSON.parse(raw) : null;
    } catch {
      value = null;
    }
  }

  const v = (value && typeof value === "object" && !Array.isArray(value) ? value : {}) as Partial<ThemeRecipe>;
  return {
    ...DEFAULT_RECIPE,
    ...v,
    colors: { ...DEFAULT_RECIPE.colors, ...(v.colors ?? {}) },
    fonts: {
      ...DEFAULT_RECIPE.fonts,
      ...(v.fonts ?? {}),
      heading: { ...DEFAULT_RECIPE.fonts.heading, ...(v.fonts?.heading ?? {}) },
      body: { ...DEFAULT_RECIPE.fonts.body, ...(v.fonts?.body ?? {}) },
    },
    type: { ...DEFAULT_RECIPE.type, ...(v.type ?? {}) },
    shape: { ...DEFAULT_RECIPE.shape, ...(v.shape ?? {}) },
    layout: { ...DEFAULT_RECIPE.layout, ...(v.layout ?? {}) },
  };
}

/** Applies a preset but keeps the theme's locks (they are not part of a look). */
export function applyPreset(current: ThemeRecipe, preset: ThemeRecipe, presetId: string): ThemeRecipe {
  return { ...toRecipe(preset), basedOn: presetId, locks: current.locks ?? null, overrides: null };
}

export function isLocked(recipe: ThemeRecipe, panel: Panel, canManageLocks: boolean): boolean {
  return !canManageLocks && (recipe.locks ?? []).includes(panel);
}

export function normalizeHex(value: string | null | undefined): string | null {
  if (!value) return null;
  let hex = value.trim().replace(/^#/, "");
  if (/^[0-9a-f]{3}$/i.test(hex)) hex = hex.split("").map((c) => c + c).join("");
  if (/^[0-9a-f]{8}$/i.test(hex)) hex = hex.slice(0, 6);
  return /^[0-9a-f]{6}$/i.test(hex) ? `#${hex.toUpperCase()}` : null;
}

/** Adds (or replaces) the preview token on a page URL. */
export function previewUrl(pageUrl: string, queryKey: string, token: string): string {
  const url = new URL(pageUrl, window.location.origin);
  url.searchParams.set(queryKey, token);
  return url.toString();
}

/**
 * Dominant brand colours of an image (RGBA pixel data): ignores transparent, near-white, near-black
 * and grey pixels, groups similar colours and returns the most common ones, most frequent first.
 */
export function extractPalette(data: ArrayLike<number>, max = 5): string[] {
  const buckets = new Map<string, { count: number; r: number; g: number; b: number }>();
  for (let i = 0; i + 3 < data.length; i += 4) {
    const r = data[i];
    const g = data[i + 1];
    const b = data[i + 2];
    const a = data[i + 3];
    if (a < 128) continue;
    const maxC = Math.max(r, g, b);
    const minC = Math.min(r, g, b);
    if (maxC > 240 && minC > 240) continue; // white
    if (maxC < 20) continue; // black
    if (maxC - minC < 28) continue; // grey
    const key = `${r >> 5}-${g >> 5}-${b >> 5}`;
    const bucket = buckets.get(key) ?? { count: 0, r: 0, g: 0, b: 0 };
    bucket.count++;
    bucket.r += r;
    bucket.g += g;
    bucket.b += b;
    buckets.set(key, bucket);
  }

  const hex = (n: number) => Math.round(n).toString(16).padStart(2, "0").toUpperCase();
  return [...buckets.values()]
    .sort((x, y) => y.count - x.count)
    .slice(0, max)
    .map((c) => `#${hex(c.r / c.count)}${hex(c.g / c.count)}${hex(c.b / c.count)}`);
}

/** Popular, proven heading + body combinations. */
export const FONT_PAIRINGS: ReadonlyArray<{ name: string; heading: string; body: string }> = [
  { name: "Modern", heading: "google:inter", body: "google:inter" },
  { name: "Editorial", heading: "google:playfair-display", body: "google:source-sans-3" },
  { name: "Tech", heading: "google:space-grotesk", body: "google:inter" },
  { name: "Elegant", heading: "google:fraunces", body: "google:dm-sans" },
  { name: "Friendly", heading: "google:nunito", body: "google:nunito" },
  { name: "Corporate", heading: "google:montserrat", body: "google:open-sans" },
  { name: "Classic", heading: "google:lora", body: "google:lato" },
  { name: "Fast (no download)", heading: "system:sans", body: "system:sans" },
];
