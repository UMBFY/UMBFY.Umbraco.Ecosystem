/**
 * The colours a theme colour field offers as one-click choices, taken from the theme's own colour fields as they
 * stand on the open draft (0.105). Picking a ready palette, or changing any colour, changes the choices at once,
 * before the theme is saved: the saved colour schemes would lag a save behind.
 */

/** A colour offered as a choice, named by where it comes from. */
export interface Swatch {
  value: string;
  label: string;
}

/** The theme's colour fields, in the order the swatches show them. */
export const THEME_COLOUR_FIELDS = [
  ["colorPrimary", "Primary"],
  ["colorPrimaryHover", "Primary hover"],
  ["colorSecondary", "Secondary"],
  ["colorAccent", "Accent"],
  ["colorHeading", "Heading"],
  ["colorText", "Text"],
  ["colorLinkHover", "Link hover"],
  ["colorDark", "Dark"],
  ["colorBackground", "Background"],
] as const;

/** The brand colours that get lighter and darker variations. */
const VARIED = ["colorPrimary", "colorSecondary", "colorAccent"] as const;

/** How far each variation moves towards white (positive) or black (negative). */
const STEPS: readonly [number, string][] = [
  [0.9, "lightest"],
  [0.7, "lighter"],
  [0.4, "light"],
  [-0.3, "dark"],
];

const HEX = /^#(?:[0-9a-f]{3}|[0-9a-f]{6})$/i;

/** The page background's words, as the colour each one draws. */
const WORDS: Record<string, string> = { white: "#ffffff", warm: "#fdf8f3", cool: "#f4f7fb", tinted: "#f3f2fb" };

export const expandHex = (hex: string): string =>
  hex.length === 4 ? `#${hex[1]}${hex[1]}${hex[2]}${hex[2]}${hex[3]}${hex[3]}`.toLowerCase() : hex.toLowerCase();

/** A field's value as a hex colour, or undefined when it is empty or not a colour. */
export function asHex(value: unknown): string | undefined {
  if (typeof value !== "string") return undefined;
  const v = value.trim().toLowerCase();
  if (HEX.test(v)) return expandHex(v);
  return WORDS[v];
}

/** Mixes a hex colour towards white (amount > 0) or black (amount < 0). */
export function mix(hex: string, amount: number): string {
  const target = amount > 0 ? 255 : 0;
  const t = Math.abs(amount);
  const channels = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
  return `#${channels.map((c) => Math.round(c + (target - c) * t).toString(16).padStart(2, "0")).join("")}`;
}

/**
 * The theme's own colours (each once), then lighter and darker variations of its primary, secondary and accent.
 * Empty when the draft has no colours yet, so the field can fall back to the saved theme's schemes.
 */
export function themeSwatches(values: Record<string, unknown>): { colours: Swatch[]; variations: Swatch[] } {
  const seen = new Set<string>();
  const colours: Swatch[] = [];
  for (const [alias, label] of THEME_COLOUR_FIELDS) {
    const hex = asHex(values[alias]);
    if (!hex || seen.has(hex)) continue;
    seen.add(hex);
    colours.push({ value: hex, label });
  }

  const variations: Swatch[] = [];
  for (const alias of VARIED) {
    const hex = asHex(values[alias]);
    if (!hex) continue;
    const label = THEME_COLOUR_FIELDS.find(([a]) => a === alias)![1];
    for (const [amount, name] of STEPS) {
      const v = mix(hex, amount);
      if (seen.has(v)) continue;
      seen.add(v);
      variations.push({ value: v, label: `${label}, ${name}` });
    }
  }

  return { colours, variations };
}
