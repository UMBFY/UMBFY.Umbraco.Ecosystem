import type { ThemeDesignerPalette, ThemeDesignerPreset } from "../api/theme-designer.api.js";
import type { ReplacedField, ReplacedGroup } from "../modals/replace-values-modal.token.js";
import { readPaletteValue } from "./palette-library.js";
import { THEME_COLOUR_FIELDS, expandHex } from "./theme-swatches.js";

/**
 * Where a theme's values come from. The theme stores the design ("Based on") and the palette last applied, so a value
 * that is not theirs has been changed since. Picking another design or palette asks before it replaces such a value,
 * and Reset puts the design's or palette's own colour back.
 */

/** The colour fields in the blocks an editor thinks in. */
export const COLOUR_BLOCKS: ReadonlyArray<{ title: string; aliases: readonly string[] }> = [
  { title: "Brand", aliases: ["colorPrimary", "colorPrimaryHover", "colorSecondary", "colorAccent"] },
  { title: "Text", aliases: ["colorHeading", "colorText", "colorLinkHover"] },
  { title: "Page and sections", aliases: ["colorBackground", "colorDark"] },
];

const COLOURS: ReadonlyMap<string, string> = new Map(THEME_COLOUR_FIELDS);

/** A property value as text: a dropdown's one-item array, a number or a toggle read like the text a design sends. */
export function valueText(value: unknown): string {
  const one = Array.isArray(value) ? value.join(", ") : value;
  if (one === true) return "1";
  if (one === false) return "0";
  return typeof one === "string" || typeof one === "number" ? String(one).trim() : "";
}

/** Whether two values mean the same, whatever the letter case or the length of a hex colour. */
export function sameValue(a: unknown, b: unknown): boolean {
  const norm = (value: unknown) => {
    const text = valueText(value).toLowerCase();
    return /^#[0-9a-f]{3}$/.test(text) ? expandHex(text) : text;
  };
  return norm(a) === norm(b);
}

export interface ColourSource {
  name: string;
  /** The source's colour by field; a field it does not set is absent and left for the theme to derive. */
  values: Record<string, string>;
}

type Palette = Pick<ThemeDesignerPalette, "id" | "name" | "values">;

/** The palette last applied, ready or the theme's own. */
function paletteInUse(current: Record<string, unknown>, palettes: ReadonlyArray<Palette>): Palette | undefined {
  const stored = readPaletteValue(current.colorPalette);
  return [...palettes, ...stored.custom].find((p) => p.id === stored.selected);
}

/**
 * The palette or design the theme's colours started from. Both can be stored; the one more of the colours still
 * match is taken, and the palette when they match equally. Undefined when the theme names neither.
 */
export function colourSource(
  current: Record<string, unknown>,
  palettes: ReadonlyArray<Palette>,
  presets: ReadonlyArray<ThemeDesignerPreset>,
): ColourSource | undefined {
  const palette = paletteInUse(current, palettes);
  const preset = presets.find((p) => p.id === current.basedOn);
  const sources = [palette, preset]
    .filter((s) => !!s)
    .map((s) => ({
      name: s.name,
      values: Object.fromEntries(
        [...COLOURS.keys()].map((alias) => [alias, valueText(s.values?.[alias])]).filter(([, value]) => value),
      ) as Record<string, string>,
    }));
  const matches = (source: ColourSource) =>
    [...COLOURS.keys()].filter((alias) => sameValue(current[alias], source.values[alias])).length;
  return sources.length === 2 && matches(sources[1]) > matches(sources[0]) ? sources[1] : sources[0];
}

/** The colours that are not the source's any more, with what each was. */
export function changedColours(
  current: Record<string, unknown>,
  source: ColourSource,
): Array<{ alias: string; label: string; value: string; original: string }> {
  return [...COLOURS]
    .filter(([alias]) => !sameValue(current[alias], source.values[alias]))
    .map(([alias, label]) => ({ alias, label, value: valueText(current[alias]), original: source.values[alias] ?? "" }));
}

/** The colours changed since the source that applying `next` would replace or clear (`null` leaves a field alone). */
export function coloursReplaced(
  current: Record<string, unknown>,
  source: ColourSource | undefined,
  next: (alias: string) => string | null,
): ReplacedGroup[] {
  const own = source
    ? changedColours(current, source)
    : [...COLOURS].map(([alias, label]) => ({ alias, label, value: valueText(current[alias]) }));
  const fields = own.flatMap(({ alias, label, value }): ReplacedField[] => {
    const to = next(alias);
    return !value || to === null || sameValue(value, to) ? [] : [{ alias, label, value, next: to }];
  });
  return fields.length ? [{ title: source ? `Changed since ${source.name}` : "Set on this theme", fields }] : [];
}

/**
 * What picking a design would replace or clear and the editor should decide on: values that are not the previous
 * design's, colours of the palette in use, and what the previous design leaves behind where this one sets nothing.
 * A value the previous design set and this one sets too is simply replaced.
 */
export function designReplaced(
  preset: ThemeDesignerPreset,
  current: Record<string, unknown>,
  presets: ReadonlyArray<ThemeDesignerPreset>,
  palettes: ReadonlyArray<Palette>,
): ReplacedGroup[] {
  const previous = presets.find((p) => p.id === current.basedOn);
  const palette = paletteInUse(current, palettes);
  const changed: ReplacedField[] = [];
  const fromPalette: ReplacedField[] = [];
  const left: ReplacedField[] = [];

  // A palette also fills colours no design sets (headings, hovers); they are not the editor's own.
  const paletteOnly = [...COLOURS.keys()].filter(
    (alias) => !(alias in (preset.values ?? {})) && !!palette && sameValue(current[alias], palette.values[alias]),
  );
  for (const [alias, next] of [...Object.entries(preset.values ?? {}), ...paletteOnly.map((a) => [a, null] as const)]) {
    const value = valueText(current[alias]);
    if (alias === "basedOn" || !value || sameValue(value, next)) continue;
    const field = { alias, label: COLOURS.get(alias) ?? alias, value, next: valueText(next) };
    if (previous && sameValue(value, previous.values?.[alias])) {
      if (!field.next) left.push(field);
    } else if (palette && COLOURS.has(alias) && sameValue(value, palette.values[alias])) {
      fromPalette.push(field);
    } else {
      changed.push(field);
    }
  }

  return [
    { title: previous ? `Changed since ${previous.name}` : "Set on this theme", fields: changed },
    { title: `From the ${palette?.name} palette`, fields: fromPalette },
    { title: `Left over from ${previous?.name}, not set by ${preset.name}`, fields: left },
  ].filter((group) => group.fields.length > 0);
}
