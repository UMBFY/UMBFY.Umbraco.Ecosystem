import { contrastRatio, type DesignPalette } from "../api/design.api.js";

/**
 * 0.105: a theme's style library. The server sends the field map (StyleLibraries.cs) as the data type's
 * configuration: which theme field holds each setting of the base style, and which field of the named style
 * element holds it for a named style. The library owns no value of its own.
 */
export interface StyleLibraryField {
  role: string;
  group: string;
  baseAlias?: string | null;
  namedAlias?: string | null;
}

export interface StyleLibraryConfig {
  kind: string;
  baseName: string;
  baseDescription: string;
  collectionAlias: string;
  elementTypeKey: string;
  nameAlias: string;
  groups: { alias: string; title: string }[];
  fields: StyleLibraryField[];
}

/** Reads the configuration, which arrives as a JSON string (or already parsed). Undefined when unusable. */
export function readLibraryConfig(raw: unknown): StyleLibraryConfig | undefined {
  let value: unknown = raw;
  if (typeof raw === "string") {
    try {
      value = JSON.parse(raw);
    } catch {
      return undefined;
    }
  }

  const c = value as Partial<StyleLibraryConfig> | null;
  if (!c || typeof c !== "object" || !Array.isArray(c.fields) || !Array.isArray(c.groups)) return undefined;
  if (typeof c.collectionAlias !== "string" || typeof c.elementTypeKey !== "string") return undefined;
  return {
    kind: String(c.kind ?? ""),
    baseName: String(c.baseName ?? "Base"),
    baseDescription: String(c.baseDescription ?? ""),
    collectionAlias: c.collectionAlias,
    elementTypeKey: c.elementTypeKey,
    nameAlias: String(c.nameAlias ?? "name"),
    groups: c.groups.filter((g) => g && typeof g.alias === "string" && typeof g.title === "string"),
    fields: c.fields.filter((f) => f && typeof f.role === "string" && typeof f.group === "string"),
  };
}

/** A choice field stores a one-item array (["dark"]); every other field the value itself. */
export function scalar(value: unknown): unknown {
  return Array.isArray(value) ? value[0] : value;
}

/** True when a stored value is "empty", which means "follow the base" for a named style. */
export function isEmpty(value: unknown): boolean {
  const v = scalar(value);
  return v === undefined || v === null || (typeof v === "string" && v.trim() === "");
}

// ---------------------------------------------------------------------------------------------------------------
// The named styles' Block List value
// ---------------------------------------------------------------------------------------------------------------

export interface BlockValueEntry {
  alias: string;
  value: unknown;
  culture?: string | null;
  segment?: string | null;
  editorAlias?: string;
}

export interface BlockContentData {
  key: string;
  contentTypeKey: string;
  values: BlockValueEntry[];
}

export interface BlockListValue {
  layout: Record<string, { contentKey: string; settingsKey?: string | null }[]>;
  contentData: BlockContentData[];
  settingsData: unknown[];
  expose?: { contentKey: string; culture: string | null; segment: string | null }[];
}

const BLOCK_LIST = "Umbraco.BlockList";

/** A named style as the library shows it: its block key, its name and its values by field alias. */
export interface NamedStyle {
  key: string;
  name: string;
  values: Record<string, unknown>;
}

export function readBlockList(raw: unknown): BlockListValue {
  let value: unknown = raw;
  if (typeof raw === "string" && raw.trim() !== "") {
    try {
      value = JSON.parse(raw);
    } catch {
      value = undefined;
    }
  }

  const v = (value ?? {}) as Partial<BlockListValue>;
  return {
    layout: v.layout && typeof v.layout === "object" ? v.layout : { [BLOCK_LIST]: [] },
    contentData: Array.isArray(v.contentData) ? v.contentData : [],
    settingsData: Array.isArray(v.settingsData) ? v.settingsData : [],
    expose: Array.isArray(v.expose) ? v.expose : [],
  };
}

function layoutKey(value: BlockListValue): string {
  return Object.keys(value.layout)[0] ?? BLOCK_LIST;
}

/** The named styles in the order the editor arranged them. */
export function namedStyles(value: BlockListValue, nameAlias: string): NamedStyle[] {
  const order = (value.layout[layoutKey(value)] ?? []).map((l) => l.contentKey);
  const byKey = new Map(value.contentData.map((c) => [c.key, c]));
  const keys = [...order, ...value.contentData.map((c) => c.key).filter((k) => !order.includes(k))];
  return keys
    .map((key) => byKey.get(key))
    .filter((c): c is BlockContentData => !!c)
    .map((c) => {
      const values: Record<string, unknown> = {};
      for (const v of c.values ?? []) {
        if (!v.culture && !v.segment) values[v.alias] = v.value;
      }

      const name = typeof values[nameAlias] === "string" && values[nameAlias] ? String(values[nameAlias]) : "Untitled style";
      delete values[nameAlias];
      return { key: c.key, name, values };
    });
}

function entries(name: string, nameAlias: string, values: Record<string, unknown>, editorAliases: Record<string, string>): BlockValueEntry[] {
  const all: Record<string, unknown> = { [nameAlias]: name, ...values };
  return Object.entries(all)
    .filter(([, value]) => !isEmpty(value))
    .map(([alias, value]) => ({
      editorAlias: editorAliases[alias] ?? "Umbraco.Plain.String",
      culture: null,
      segment: null,
      alias,
      value,
    }));
}

/** Writes a named style back: replaces its values (empty ones are dropped, so they follow the base). */
export function updateNamedStyle(
  value: BlockListValue,
  key: string,
  name: string,
  nameAlias: string,
  values: Record<string, unknown>,
  editorAliases: Record<string, string>,
): BlockListValue {
  return {
    ...value,
    contentData: value.contentData.map((c) =>
      c.key === key ? { ...c, values: entries(name, nameAlias, values, editorAliases) } : c,
    ),
  };
}

/** Adds a named style at the end. Returns the new value and the style's key (its identity from then on). */
export function addNamedStyle(
  value: BlockListValue,
  elementTypeKey: string,
  name: string,
  nameAlias: string,
  values: Record<string, unknown>,
  editorAliases: Record<string, string>,
  newKey: () => string = () => crypto.randomUUID(),
): { value: BlockListValue; key: string } {
  const key = newKey();
  const layout = layoutKey(value);
  return {
    key,
    value: {
      ...value,
      layout: { ...value.layout, [layout]: [...(value.layout[layout] ?? []), { contentKey: key, settingsKey: null }] },
      contentData: [...value.contentData, { key, contentTypeKey: elementTypeKey, values: entries(name, nameAlias, values, editorAliases) }],
      expose: [...(value.expose ?? []), { contentKey: key, culture: null, segment: null }],
    },
  };
}

export function removeNamedStyle(value: BlockListValue, key: string): BlockListValue {
  const layout = layoutKey(value);
  return {
    ...value,
    layout: { ...value.layout, [layout]: (value.layout[layout] ?? []).filter((l) => l.contentKey !== key) },
    contentData: value.contentData.filter((c) => c.key !== key),
    expose: (value.expose ?? []).filter((e) => e.contentKey !== key),
  };
}

// ---------------------------------------------------------------------------------------------------------------
// Section preview, drawn from the values as they stand in the sidebar
// ---------------------------------------------------------------------------------------------------------------

const PADDING: Record<string, string> = { none: "0", compact: "20px", comfortable: "32px", spacious: "48px", extra: "64px" };
const RADIUS: Record<string, string> = { square: "0", small: "6px", rounded: "14px", large: "24px" };
const SHADOW: Record<string, string> = {
  none: "none",
  soft: "0 2px 10px rgba(15,23,42,.08)",
  medium: "0 8px 24px rgba(15,23,42,.14)",
  strong: "0 18px 40px rgba(15,23,42,.24)",
};
const BORDER: Record<string, string> = { none: "0", thin: "1px", medium: "2px", thick: "4px" };
const GAP: Record<string, string> = { none: "2px", tight: "6px", normal: "10px", relaxed: "16px" };
const ALIGN: Record<string, string> = { left: "left", start: "left", center: "center", centre: "center", right: "right", end: "right" };

/** A colour as the theme stores it (a colour scheme id, or a hex value) as CSS. Undefined when unknown. */
export function paintColour(value: unknown, palette: DesignPalette | undefined, surface: boolean): string | undefined {
  if (typeof value !== "string" || value.trim() === "") return undefined;
  const v = value.trim();
  if (/^#(?:[0-9a-f]{3}|[0-9a-f]{6}|[0-9a-f]{8})$/i.test(v)) return v;
  const scheme = palette?.schemes.find((s) => s.id === v);
  if (scheme) return surface ? scheme.background : scheme.foreground;
  return undefined;
}

/** The CSS gradient the server builds (GradientCss.cs). */
export function gradientCss(type: unknown, angle: unknown, from: string, to: string): string {
  const deg = typeof angle === "number" && Number.isFinite(angle) ? Math.min(360, Math.max(0, Math.round(angle))) : 135;
  if (type === "radial") return `radial-gradient(circle at center,${from},${to})`;
  if (type === "conic") return `conic-gradient(from ${deg}deg at 50% 50%,${from},${to},${from})`;
  return `linear-gradient(${deg}deg,${from},${to})`;
}

/** What the section preview draws, resolved from the settings by role. */
export interface SectionLook {
  background: string;
  heading: string;
  text: string;
  muted: string;
  eyebrow: string;
  link: string;
  linkHover: string;
  marker: string;
  highlight: string;
  highlightText: string;
  borderWidth: string;
  borderColor: string;
  radius: string;
  shadow: string;
  padding: string;
  gap: string;
  align: string;
  eyebrowBelow: boolean;
  eyebrowLine: "none" | "above" | "below";
  button: { background: string; text: string; border: string; hoverBackground: string; hoverText: string; outline: boolean };
}

/**
 * Resolves a section's look from its settings by role. `own` holds the style's own settings; `base` the Base
 * section's, which a named style follows wherever it leaves a setting empty.
 */
export function sectionLook(own: Record<string, unknown>, base: Record<string, unknown>, palette: DesignPalette | undefined): SectionLook {
  const get = (role: string): unknown => scalar(isEmpty(own[role]) ? base[role] : own[role]);
  const str = (role: string): string => {
    const v = get(role);
    return typeof v === "string" ? v : "";
  };

  const schemeId = str("scheme");
  const scheme = palette?.schemes.find((s) => s.id === schemeId);
  const surface = scheme?.background ?? "#ffffff";
  const ink = scheme?.foreground ?? "#1f2937";

  let background = surface;
  const from = paintColour(get("gradientFrom"), palette, true);
  const to = paintColour(get("gradientTo"), palette, true);
  if (from && to) background = gradientCss(get("gradientType"), get("gradientAngle"), from, to);

  const text = paintColour(get("textColor"), palette, false) ?? ink;
  const link = paintColour(get("linkColor"), palette, false) ?? scheme?.link ?? text;
  const buttonStyle = palette?.buttonStyles.find((b) => b.id === str("buttons")) ?? palette?.buttonStyles[0];
  const preview = buttonStyle?.preview ?? undefined;
  const outline = buttonStyle?.base === "outline" || buttonStyle?.base === "ghost";
  const buttonBackground = preview?.background ?? (outline ? "transparent" : link);
  // With no resolved colours, a solid button takes the label (white or near-black) that reads on its fill.
  const readableOn = (fill: string): string =>
    /^#[0-9a-f]{6}$/i.test(fill) && contrastRatio(fill, "#111827") > contrastRatio(fill, "#ffffff") ? "#111827" : "#ffffff";
  const buttonText = preview?.text ?? (outline ? link : readableOn(buttonBackground));
  const eyebrowLine = str("eyebrowLine");

  return {
    background,
    heading: paintColour(get("headingColor"), palette, false) ?? text,
    text,
    muted: paintColour(get("mutedColor"), palette, false) ?? scheme?.muted ?? text,
    eyebrow: paintColour(get("eyebrowColor"), palette, false) ?? link,
    link,
    linkHover: paintColour(get("linkHoverColor"), palette, false) ?? scheme?.hover ?? link,
    marker: paintColour(get("markerColor"), palette, false) ?? link,
    highlight: paintColour(get("highlightColor"), palette, true) ?? "rgba(250,204,21,.45)",
    highlightText: paintColour(get("highlightTextColor"), palette, false) ?? text,
    borderWidth: BORDER[str("border")] ?? "0",
    borderColor: paintColour(get("borderColor"), palette, false) ?? scheme?.border ?? "rgba(15,23,42,.15)",
    radius: RADIUS[str("radius")] ?? "0",
    shadow: SHADOW[str("shadow")] ?? "none",
    padding: PADDING[str("padding")] ?? PADDING.comfortable,
    gap: GAP[str("gap")] ?? GAP.normal,
    align: ALIGN[str("align")] ?? "left",
    eyebrowBelow: str("eyebrowPosition") === "below",
    eyebrowLine: eyebrowLine === "above" || eyebrowLine === "below" ? eyebrowLine : "none",
    button: {
      background: buttonBackground,
      text: buttonText,
      border: preview?.border ?? (outline ? buttonText : buttonBackground),
      hoverBackground: preview?.hoverBackground ?? buttonBackground,
      hoverText: preview?.hoverText ?? buttonText,
      outline,
    },
  };
}

/** The look as CSS custom properties on the preview band. */
export function sectionLookVars(look: SectionLook): string {
  return [
    `--bg:${look.background}`,
    `--heading:${look.heading}`,
    `--text:${look.text}`,
    `--muted:${look.muted}`,
    `--eyebrow:${look.eyebrow}`,
    `--link:${look.link}`,
    `--link-hover:${look.linkHover}`,
    `--marker:${look.marker}`,
    `--highlight:${look.highlight}`,
    `--highlight-text:${look.highlightText}`,
    `--border-width:${look.borderWidth}`,
    `--border-color:${look.borderColor}`,
    `--radius:${look.radius}`,
    `--shadow:${look.shadow}`,
    `--pad:${look.padding}`,
    `--gap:${look.gap}`,
    `--align:${look.align}`,
    `--btn-bg:${look.button.background}`,
    `--btn-text:${look.button.text}`,
    `--btn-border:${look.button.border}`,
    `--btn-hover-bg:${look.button.hoverBackground}`,
    `--btn-hover-text:${look.button.hoverText}`,
  ].join(";");
}

/** Maps values by field alias to values by role, for the base style or a named one. */
export function byRole(config: StyleLibraryConfig, values: Record<string, unknown>, which: "base" | "named"): Record<string, unknown> {
  const out: Record<string, unknown> = {};
  for (const field of config.fields) {
    const alias = which === "base" ? field.baseAlias : field.namedAlias;
    if (alias && alias in values) out[field.role] = values[alias];
  }

  return out;
}
