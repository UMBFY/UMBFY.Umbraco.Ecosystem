import { THEME_COLOUR_FIELDS, asHex, mix, type Swatch } from "./theme-swatches.js";
import { contrastRatio } from "../api/design.api.js";

/**
 * The theme's own colour palettes (0.105), kept in the Colours tab's palette field beside the id of the palette
 * last applied. A theme that saved none still stores a bare id, as before; one that saved any stores
 * `{"selected":"…","custom":[…]}`. Everything read back is cleaned: a colour must be a hex colour (or, for the
 * background, one of its words), so nothing but a colour ever reaches a style attribute.
 */
export interface CustomPalette {
  id: string;
  name: string;
  values: Record<string, string>;
}

export interface PaletteFieldValue {
  selected: string;
  custom: CustomPalette[];
}

export const CUSTOM_PREFIX = "custom-";
export const MAX_CUSTOM_PALETTES = 24;
export const MAX_NAME = 40;

const BACKGROUND_WORDS = new Set(["white", "warm", "cool", "tinted"]);
const ALIASES = THEME_COLOUR_FIELDS.map(([alias]) => alias) as readonly string[];
const ID = /^custom-[0-9]{1,4}$/;

/** A colour as stored: a lower-case hex colour, or a background word on the background field. */
function cleanColour(alias: string, value: unknown): string | undefined {
  if (typeof value !== "string") return undefined;
  const v = value.trim().toLowerCase();
  if (alias === "colorBackground" && BACKGROUND_WORDS.has(v)) return v;
  return /^#(?:[0-9a-f]{3}|[0-9a-f]{6})$/.test(v) ? v : undefined;
}

/** Only the theme's colour fields, each a real colour. */
export function cleanValues(raw: unknown): Record<string, string> {
  const values: Record<string, string> = {};
  if (!raw || typeof raw !== "object") return values;
  for (const alias of ALIASES) {
    const colour = cleanColour(alias, (raw as Record<string, unknown>)[alias]);
    if (colour) values[alias] = colour;
  }
  return values;
}

export function readPaletteValue(raw: unknown): PaletteFieldValue {
  if (typeof raw !== "string" || raw.trim() === "") return { selected: "", custom: [] };
  const text = raw.trim();
  if (!text.startsWith("{")) return { selected: text, custom: [] };
  try {
    const parsed = JSON.parse(text) as { selected?: unknown; custom?: unknown };
    const custom: CustomPalette[] = [];
    const ids = new Set<string>();
    for (const entry of Array.isArray(parsed.custom) ? parsed.custom : []) {
      if (!entry || typeof entry !== "object") continue;
      const { id, name, values } = entry as Record<string, unknown>;
      if (typeof id !== "string" || !ID.test(id) || ids.has(id)) continue;
      const clean = cleanValues(values);
      if (!clean.colorPrimary) continue;
      ids.add(id);
      custom.push({ id, name: typeof name === "string" && name.trim() ? name.trim().slice(0, MAX_NAME) : "My palette", values: clean });
      if (custom.length === MAX_CUSTOM_PALETTES) break;
    }
    return { selected: typeof parsed.selected === "string" ? parsed.selected.slice(0, 64) : "", custom };
  } catch {
    return { selected: "", custom: [] };
  }
}

/** A bare id while the theme has no palettes of its own, so the stored value only grows when it must. */
export function writePaletteValue(value: PaletteFieldValue): string {
  if (value.custom.length === 0) return value.selected;
  return JSON.stringify({ selected: value.selected, custom: value.custom });
}

/** The next free id: custom-1, custom-2… never reusing one, so "selected" cannot point at a newer palette. */
export function nextPaletteId(custom: readonly CustomPalette[]): string {
  const used = custom.map((p) => Number(p.id.slice(CUSTOM_PREFIX.length))).filter(Number.isFinite);
  return `${CUSTOM_PREFIX}${(used.length ? Math.max(...used) : 0) + 1}`;
}

export interface PaletteCheck {
  label: string;
  ratio: number;
  pass: boolean;
}

/**
 * The checks an editor most needs before reusing a palette: body text and headings on the page background
 * (WCAG AA 4.5:1), and a button's white label on the primary colour (4.5:1). Empty text and heading colours are
 * derived dark by the theme, so they are checked as near-black.
 */
export function paletteChecks(values: Record<string, string>): PaletteCheck[] {
  const background = asHex(values.colorBackground) ?? "#ffffff";
  const checks: [string, string | undefined][] = [
    ["Text on background", asHex(values.colorText) ?? "#1f2937"],
    ["Headings on background", asHex(values.colorHeading) ?? "#111827"],
    ["Button label on primary", values.colorPrimary ? "#ffffff" : undefined],
  ];
  return checks
    .filter(([, fg]) => fg)
    .map(([label, fg]) => {
      const ratio = label.startsWith("Button")
        ? contrastRatio(fg!, asHex(values.colorPrimary) ?? "#000000")
        : contrastRatio(fg!, background);
      return { label, ratio: Math.round(ratio * 10) / 10, pass: ratio >= 4.5 };
    });
}

/** Colours of the theme's own palettes, each once, for the colour fields' "Your palettes" row. */
export function paletteSwatches(custom: readonly CustomPalette[], skip: ReadonlySet<string> = new Set(), limit = 16): Swatch[] {
  const seen = new Set(skip);
  const out: Swatch[] = [];
  for (const palette of custom) {
    for (const [alias, label] of THEME_COLOUR_FIELDS) {
      const hex = asHex(palette.values[alias]);
      if (!hex || seen.has(hex)) continue;
      seen.add(hex);
      out.push({ value: hex, label: `${palette.name}, ${label.toLowerCase()}` });
      if (out.length === limit) return out;
    }
  }
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// Colour scales (0.105): lighter and darker steps of a colour, so an editor can see its range and pick a hover,
// secondary or text colour that belongs with it.
// ---------------------------------------------------------------------------------------------------------------

/** Steps from lightest (50) to darkest (900); 500 is the colour itself. */
const SCALE: readonly [string, number][] = [
  ["50", 0.9],
  ["100", 0.75],
  ["200", 0.55],
  ["300", 0.35],
  ["400", 0.15],
  ["500", 0],
  ["600", -0.15],
  ["700", -0.3],
  ["800", -0.45],
  ["900", -0.6],
];

export interface ScaleStep {
  step: string;
  hex: string;
  /** Contrast against the palette's page background, when it has one. */
  onPage?: number;
}

/** The ten-step scale of a colour (50 lightest, 500 itself, 900 darkest). */
export function colourScale(hex: string, page?: string): ScaleStep[] {
  const base = asHex(hex);
  if (!base) return [];
  const bg = page ? asHex(page) : undefined;
  return SCALE.map(([step, amount]) => {
    const v = amount === 0 ? base : mix(base, amount);
    return { step, hex: v, onPage: bg ? Math.round(contrastRatio(v, bg) * 10) / 10 : undefined };
  });
}

/**
 * Which field a field's scale is drawn from: hover colours come from the primary, an empty secondary or accent
 * from the primary, and an empty heading or text colour from the dark colour. Otherwise the field itself.
 */
export function scaleSource(alias: string, values: Record<string, string>): string {
  const has = (a: string) => !!asHex(values[a]);
  switch (alias) {
    case "colorPrimaryHover":
    case "colorLinkHover":
      return "colorPrimary";
    case "colorSecondary":
    case "colorAccent":
      return has(alias) ? alias : "colorPrimary";
    case "colorHeading":
      return has(alias) ? alias : has("colorText") ? "colorText" : "colorDark";
    case "colorText":
      return has(alias) ? alias : "colorDark";
    default:
      return alias;
  }
}

/** The scale to offer under a field, with the name of the colour it comes from. */
export function scaleFor(alias: string, values: Record<string, string>): { from: string; own: boolean; steps: ScaleStep[] } | undefined {
  const source = scaleSource(alias, values);
  const steps = colourScale(values[source] ?? "", values.colorBackground);
  if (steps.length === 0) return undefined;
  const from = THEME_COLOUR_FIELDS.find(([a]) => a === source)?.[1] ?? source;
  return { from, own: source === alias, steps };
}
