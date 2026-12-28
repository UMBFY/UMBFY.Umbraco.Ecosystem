import type { DesignTextPreset } from "../api/design.api.js";
import type { TypographyStyleValue } from "./contracts.js";

/** Text presets as editors see them; each applies one theme typography role (kept in sync with the server). */
export const TEXT_PRESETS: DesignTextPreset[] = [
  { id: "display-xl", name: "Display XL", roleId: "type.display-xl", group: "Display", builtIn: true },
  { id: "display-l", name: "Display L", roleId: "type.display-l", group: "Display", builtIn: true },
  { id: "display-m", name: "Display M", roleId: "type.h1", group: "Display", builtIn: true },
  { id: "heading-xl", name: "Heading XL", roleId: "type.h2", group: "Heading", builtIn: true },
  { id: "heading-l", name: "Heading L", roleId: "type.h3", group: "Heading", builtIn: true },
  { id: "heading-m", name: "Heading M", roleId: "type.h4", group: "Heading", builtIn: true },
  { id: "heading-s", name: "Heading S", roleId: "type.h5", group: "Heading", builtIn: true },
  { id: "body-l", name: "Body L", roleId: "type.body-large", group: "Body", builtIn: true },
  { id: "body-m", name: "Body M", roleId: "type.body", group: "Body", builtIn: true },
  { id: "body-s", name: "Body S", roleId: "type.body-small", group: "Body", builtIn: true },
  { id: "caption", name: "Caption", roleId: "type.caption", group: "Small", builtIn: true },
  { id: "eyebrow", name: "Eyebrow", roleId: "type.label", group: "Small", builtIn: true },
];

/**
 * Scheme-relative text colours (SK-08.14). Absolute color.text.* tokens were unused in practice —
 * these follow the section's colour scheme instead (uSkinned-style).
 */
export const TEXT_COLOR_ROLES = [
  { value: "scheme.fg", label: "Text", hint: "The main text colour of the background" },
  { value: "scheme.muted", label: "Muted", hint: "Softer secondary text" },
  { value: "scheme.link", label: "Link", hint: "Link colour of the scheme" },
  { value: "brand", label: "Brand", hint: "Primary brand colour" },
] as const;

const o = (values: string[], labels: string[]) => values.map((value, i) => ({ value, label: labels[i] }));

export const TYPE_OPTIONS = {
  weight: o(["regular", "medium", "semibold", "bold"], ["Regular", "Medium", "Semibold", "Bold"]),
  lineHeight: o(["tight", "normal", "relaxed"], ["Tight", "Normal", "Relaxed"]),
  letterSpacing: o(["tight", "normal", "wide"], ["Tight", "Normal", "Wide"]),
  family: o(["heading", "body", "mono"], ["Heading font", "Body font", "Monospace"]),
  transform: o(["none", "uppercase", "capitalize"], ["As typed", "UPPERCASE", "Capitalise Words"]),
  alignment: o(["start", "center", "end", "justify"], ["Start", "Centre", "End", "Justify"]),
  weightValue: (v?: string) => ({ regular: "400", medium: "500", semibold: "600", bold: "700" })[v ?? ""] as string | undefined,
  lineHeightValue: (v?: string) => ({ tight: "1.15", normal: "1.45", relaxed: "1.75" })[v ?? ""] as string | undefined,
  letterSpacingValue: (v?: string) => ({ tight: "-0.02em", normal: "normal", wide: "0.06em" })[v ?? ""] as string | undefined,
};

/** Visual left / centre / right chips (justify stays under More options). */
export const ALIGN_CHIPS = [
  { value: "start", label: "Left", icon: "◀▮" },
  { value: "center", label: "Centre", icon: "▮◆▮" },
  { value: "end", label: "Right", icon: "▮▶" },
] as const;

const ALL_ELEMENTS = ["h1", "h2", "h3", "h4", "h5", "h6", "p", "span", "div"];

/** Allowed elements from data type configuration ("h2,h3,p" or an array); unknown entries are dropped. */
export function elementsFromConfig(raw: unknown): string[] {
  const list = Array.isArray(raw) ? raw : typeof raw === "string" ? raw.split(",") : [];
  return list
    .map((e) => (typeof e === "string" ? e : (e as { value?: string })?.value ?? "").trim().toLowerCase())
    .filter((e, i, all) => ALL_ELEMENTS.includes(e) && all.indexOf(e) === i);
}

export function presetForRole(presets: DesignTextPreset[], roleId?: string): DesignTextPreset | undefined {
  return roleId ? presets.find((p) => p.roleId === roleId) : undefined;
}

/** One-line summary, e.g. "H2 · Display L · Bold". */
export function typographySummary(value: TypographyStyleValue, presets: DesignTextPreset[], defaultElement: string): string {
  const parts: string[] = [];
  const element = value.element || defaultElement;
  if (element) parts.push(element.toUpperCase());
  parts.push(presetForRole(presets, value.roleId)?.name ?? "Theme size");
  const weight = TYPE_OPTIONS.weight.find((w) => w.value === value.weight)?.label;
  if (weight) parts.push(weight);
  if (value.alignment === "center" || value.alignment === "end") {
    parts.push(value.alignment === "center" ? "Centre" : "Right");
  }
  if (value.responsive?.tablet || value.responsive?.mobile) parts.push("per device");
  return parts.join(" · ");
}

/** Settings a block's Heading editor owns (0.77); stored here they still apply, so the picker shows and clears them. */
export function headingOwnedSettings(value: TypographyStyleValue): Array<{ key: keyof TypographyStyleValue; label: string }> {
  const owned: Array<{ key: keyof TypographyStyleValue; label: string }> = [];
  if (value.element) owned.push({ key: "element", label: `HTML tag ${value.element}` });
  if (value.alignment) owned.push({ key: "alignment", label: `alignment ${value.alignment === "start" ? "left" : value.alignment === "end" ? "right" : value.alignment}` });
  if (value.weight) owned.push({ key: "weight", label: `weight ${value.weight}` });
  return owned;
}

/** Looks offered for a heading: the theme's own styles, Display and Heading sizes, and the current one if it is another. */
export function headingLooks(presets: ReadonlyArray<DesignTextPreset>, current: string | undefined): DesignTextPreset[] {
  return presets.filter((p) => p.builtIn === false || p.group === "Display" || p.group === "Heading" || p.roleId === current);
}
