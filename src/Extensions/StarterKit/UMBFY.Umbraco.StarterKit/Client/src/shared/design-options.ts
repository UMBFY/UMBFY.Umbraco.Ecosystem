import { html, nothing } from "@umbraco-cms/backoffice/external/lit";
import type { VisualOption } from "./visual-controls.js";
import { contrastLabel } from "./design-palette.js";
import { BUILT_IN_BUTTON_STYLES, buttonPreviewStyle } from "./buttons.js";
import { BUTTON_DEFAULT_ID } from "./theme-designer.js";
import { themeStyleOptions, type StylePickerOption } from "./style-picker.js";
import type {
  DesignButtonStyle,
  DesignPalette,
  DesignScheme,
  DesignSectionStyle,
} from "../api/design.api.js";

/**
 * One place that turns a theme's own design registries into picker options (V1 issue #434).
 *
 * Every native field that names something the theme defines — a button style, a band style, a font, a colour
 * scheme — draws its choices from here, so a new registry is added once and every picker that points at it
 * gets the tiles. A picker only decides *how the value is stored*; *what the options are* is this module's job.
 */
export type DesignSourceKind = "buttons" | "sections" | "fonts" | "schemes";

const KINDS: readonly DesignSourceKind[] = ["buttons", "sections", "fonts", "schemes"];

/** The data type's `source` setting (older data types say `registry`); unknown words mean buttons. */
export function designSourceKind(
  value: string | null | undefined,
  fallback: DesignSourceKind = "buttons",
): DesignSourceKind {
  const found = KINDS.find((kind) => kind === value);
  return found ?? fallback;
}

/** What the group of tiles is called, for assistive technology. */
export function designSourceLabel(kind: DesignSourceKind): string {
  switch (kind) {
    case "sections":
      return "Band style";
    case "fonts":
      return "Font";
    case "schemes":
      return "Colour scheme";
    default:
      return "Button style";
  }
}

/** Title case for an id the palette does not describe ("brand-dark" → "Brand dark"). */
function humanise(id: string): string {
  const words = id.replace(/[-_]+/g, " ").trim();
  return words.length ? words[0].toUpperCase() + words.slice(1) : id;
}

const RADIUS: Record<string, string> = { square: "0", small: "3px", rounded: "6px", large: "10px" };

function schemeOf(schemes: readonly DesignScheme[], id: string | null | undefined): DesignScheme | undefined {
  return id ? schemes.find((s) => s.id === id) : undefined;
}

/** A small band drawn with the style's own colours and frame. */
function bandPreview(style: DesignSectionStyle, schemes: readonly DesignScheme[]): string {
  const own = schemeOf(schemes, style.scheme);
  const from = schemeOf(schemes, style.gradientFrom);
  const to = schemeOf(schemes, style.gradientTo);
  const page = schemeOf(schemes, "page");
  const background =
    from && to
      ? `linear-gradient(${style.gradientAngle ?? 135}deg, ${from.background}, ${to.background})`
      : (own?.background ?? page?.background ?? "var(--uui-color-surface)");
  return [
    `background:${background}`,
    `color:${own?.foreground ?? from?.foreground ?? page?.foreground ?? "inherit"}`,
    `border-radius:${RADIUS[style.radius ?? "rounded"] ?? RADIUS.rounded}`,
    `border:${style.border && style.border !== "none" ? `1px solid ${own?.border ?? "currentColor"}` : "1px solid transparent"}`,
  ].join(";");
}

/**
 * The theme's colour schemes. When the palette could not be loaded the data type's own values are listed by
 * name, so the field still works — with nothing to draw, since only the theme knows its colours.
 */
function schemesOf(palette: DesignPalette | undefined, items: readonly string[]): DesignScheme[] {
  const live = palette?.schemes ?? [];
  if (live.length) return [...live];
  return items.map((id) => ({
    id,
    name: humanise(id),
    builtIn: true,
    background: "",
    foreground: "",
    muted: "",
    link: "",
    border: "",
    hover: "",
    checks: [],
  }));
}

/** The scheme's own text-on-surface check, so a low-contrast scheme is visible before it is chosen. */
function schemeContrast(scheme: DesignScheme): string | undefined {
  const check = scheme.checks?.find((c) => c.pair === "text") ?? scheme.checks?.[0];
  return check ? contrastLabel(check.ratio, check.required) : undefined;
}

/** What the picker lists, for the "this theme no longer defines it" check and the summary. */
export function designStyleOptions(
  kind: DesignSourceKind,
  palette: DesignPalette | undefined,
  items: readonly string[] = [],
): StylePickerOption[] {
  if (kind === "schemes") {
    return schemesOf(palette, items).map((s) => ({ id: s.id, name: s.name }));
  }

  return themeStyleOptions(kind, palette, BUILT_IN_BUTTON_STYLES, BUTTON_DEFAULT_ID);
}

/** The tiles themselves: each option drawn as it actually looks in this theme. */
export function designOptions(
  kind: DesignSourceKind,
  palette: DesignPalette | undefined,
  items: readonly string[] = [],
): VisualOption[] {
  const schemes = palette?.schemes ?? [];

  if (kind === "schemes") {
    return schemesOf(palette, items).map((scheme) => {
      const body = scheme.muted || scheme.foreground;
      return {
        value: scheme.id,
        label: scheme.name,
        ariaLabel: `${scheme.name} colour scheme`,
        help: schemeContrast(scheme),
        visual: scheme.background.length
          ? html`<span
              class="sk-scheme"
              style=${`background:${scheme.background};color:${scheme.foreground};border-color:${scheme.border || "transparent"}`}>
              <span class="sk-scheme__h" style=${`background:${scheme.foreground}`}></span>
              <span class="sk-scheme__t" style=${`background:${body}`}></span>
              <span class="sk-scheme__t sk-scheme__t--short" style=${`background:${body}`}></span>
              <span class="sk-scheme__a" style=${`background:${scheme.link || scheme.foreground}`}></span>
            </span>`
          : nothing,
      };
    });
  }

  if (kind === "fonts") {
    // Each face drawn in itself, at the style and weight the library entry names, so the row is picked by
    // sight. The family is already loaded by the page's own theme CSS when the theme is in use.
    return (palette?.fonts ?? []).map((font) => ({
      value: font.id,
      label: font.name,
      ariaLabel: `${font.name} font`,
      visual: html`<span
        class="sk-font-preview"
        style=${`font-family:${font.stack};font-style:${font.style};font-weight:${font.weight}`}
        >Aa</span
      >`,
    }));
  }

  if (kind === "sections") {
    return (palette?.sectionStyles ?? []).map((style) => ({
      value: style.id,
      label: style.name,
      ariaLabel: `${style.name} band style`,
      visual: html`<span class="sk-band" style=${bandPreview(style, schemes)}>Aa</span>`,
    }));
  }

  const buttons: readonly DesignButtonStyle[] = palette?.buttonStyles?.length
    ? palette.buttonStyles
    : BUILT_IN_BUTTON_STYLES;
  return buttons.map((style) => ({
    value: style.id,
    label: style.name,
    ariaLabel: `${style.name} button style`,
    visual: html`<span class="sk-btn-preview" style=${buttonPreviewStyle(style, schemes, "small")}>Button</span>`,
  }));
}

/** The one note a source shows when it has nothing to offer, or nothing to offer it with. */
export function designEmptyNote(
  kind: DesignSourceKind,
  palette: DesignPalette | undefined,
  loaded: boolean,
): string | undefined {
  if (!loaded) return undefined;
  if (!palette) {
    return kind === "schemes"
      ? "This theme's colours could not be loaded, so the schemes are listed by name only."
      : "This theme's styles could not be loaded, so only the stored value is shown.";
  }

  if (kind === "fonts" && (palette.fonts?.length ?? 0) === 0) {
    return "This theme's Font Library is empty. Add a font to it on the theme's Fonts tab, then pick it here.";
  }

  return undefined;
}
