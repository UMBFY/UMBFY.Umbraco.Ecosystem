/** Header Design model (mirrors SiteBuilder/Header/HeaderDesign.cs) and pure helpers. */

import { parseChoices, setChoice, type ChoiceValue } from "./choices.js";

/** Appearances shared by initial and scrolled states. */
export const HEADER_APPEARANCES = [
  "solid",
  "translucent",
  "transparent",
  "brand",
  "dark",
  "glass",
  "dark-glass",
  "gradient",
] as const;

export type HeaderAppearance = (typeof HEADER_APPEARANCES)[number];

export interface HeaderDesign {
  width?: "standard" | "wide" | "full" | null;
  height?: "compact" | "standard" | "tall" | null;
  paddingX?: "tight" | "standard" | "roomy" | null;
  paddingY?: "none" | "small" | "medium" | null;
  logoPosition?: "start" | "center" | null;
  menuAlign?: "start" | "center" | "end" | null;
  menuGap?: "tight" | "standard" | "loose" | null;
  ctaPosition?: "end" | "menu" | "hidden" | null;
  background?: HeaderAppearance | null;
  borderPosition?: "none" | "bottom" | "top" | "both" | "around" | null;
  borderWidth?: "thin" | "medium" | "thick" | null;
  radius?: "none" | "small" | "medium" | "large" | "pill" | null;
  shadow?: "none" | "subtle" | "soft" | "elevated" | "floating" | null;
  offset?: "none" | "small" | "medium" | "large" | null;
  hideOnScroll?: boolean | null;
  scrollBackground?: "none" | "solid" | "elevate" | "change" | null;
  scrolledAppearance?: HeaderAppearance | null;
  mobileLayout?: "drawer" | "fullscreen" | "dropdown" | null;
  glassOpacity?: number | null;
  glassBlur?: number | null;
  glassSaturation?: number | null;
  glassBorderOpacity?: number | null;
  glassTransition?: boolean | null;
  /** Bottom dock (0.95): the header's own menu entries in a bar fixed to the bottom of the screen. */
  dock?: "off" | "phone" | "tablet" | "always" | null;
  dockStyle?: "bar" | "floating" | null;
  dockBackground?: "solid" | "glass" | "brand" | "dark" | null;
  dockLabels?: "below" | "icons" | "text" | null;
  dockMenu?: "dock" | "both" | "header" | null;
  dockAction?: "none" | "button" | "phone" | null;
  dockItems?: "3" | "4" | "5" | null;
  dockHideOnScroll?: boolean | null;
}

export type HeaderOption = Exclude<
  keyof HeaderDesign,
  "hideOnScroll" | "glassOpacity" | "glassBlur" | "glassSaturation" | "glassBorderOpacity" | "glassTransition" | "dockHideOnScroll"
>;

/** True when the bottom dock shows on some screen size. */
export const hasDock = (design: HeaderDesign): boolean =>
  design.dock === "phone" || design.dock === "tablet" || design.dock === "always";

/** Labels for appearance cards (translucent kept as Frosted Glass for saved designs). */
export const APPEARANCE_LABELS: Record<HeaderAppearance, string> = {
  solid: "Solid",
  translucent: "Frosted Glass",
  glass: "Frosted Glass",
  "dark-glass": "Dark Glass",
  transparent: "Transparent",
  gradient: "Gradient",
  brand: "Brand colour",
  dark: "Dark",
};

/** Appearances offered in the editor (translucent is accepted on read but not offered as a new tile). */
export const APPEARANCE_EDITOR_CHOICES: ReadonlyArray<readonly [HeaderAppearance, string]> = [
  ["transparent", "Transparent"],
  ["solid", "Solid"],
  ["gradient", "Gradient"],
  ["glass", "Frosted Glass"],
  ["dark-glass", "Dark Glass"],
  ["brand", "Brand colour"],
  ["dark", "Dark"],
];

/** Every choice, in display order, with its label. Must match HeaderDesign.Choices on the server. */
export const HEADER_CHOICES: Record<HeaderOption, ReadonlyArray<readonly [string, string]>> = {
  width: [["standard", "Standard"], ["wide", "Wide"], ["full", "Full width"]],
  height: [["compact", "Compact"], ["standard", "Standard"], ["tall", "Tall"]],
  paddingX: [["tight", "Tight"], ["standard", "Standard"], ["roomy", "Roomy"]],
  paddingY: [["none", "None"], ["small", "Small"], ["medium", "Medium"]],
  logoPosition: [["start", "Left"], ["center", "Centre"]],
  menuAlign: [["start", "Next to logo"], ["center", "Centre"], ["end", "Right"]],
  menuGap: [["tight", "Tight"], ["standard", "Standard"], ["loose", "Loose"]],
  ctaPosition: [["end", "At the end"], ["menu", "After the menu"], ["hidden", "Hidden"]],
  background: [
    ["solid", "Solid"],
    ["translucent", "Frosted Glass"],
    ["transparent", "Transparent"],
    ["brand", "Brand colour"],
    ["dark", "Dark"],
    ["glass", "Frosted Glass"],
    ["dark-glass", "Dark Glass"],
    ["gradient", "Gradient"],
  ],
  borderPosition: [["none", "None"], ["bottom", "Bottom"], ["top", "Top"], ["both", "Top & bottom"], ["around", "All around"]],
  borderWidth: [["thin", "Thin"], ["medium", "Medium"], ["thick", "Thick"]],
  radius: [["none", "Square"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"], ["pill", "Pill"]],
  shadow: [["none", "None"], ["subtle", "Subtle"], ["soft", "Soft"], ["elevated", "Elevated"], ["floating", "Floating"]],
  offset: [["none", "None"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]],
  scrollBackground: [
    ["none", "Keep same appearance"],
    ["solid", "Solid on scroll"],
    ["elevate", "Elevate on scroll"],
    ["change", "Change appearance"],
  ],
  scrolledAppearance: [
    ["solid", "Solid"],
    ["translucent", "Frosted Glass"],
    ["transparent", "Transparent"],
    ["brand", "Brand colour"],
    ["dark", "Dark"],
    ["glass", "Frosted Glass"],
    ["dark-glass", "Dark Glass"],
    ["gradient", "Gradient"],
  ],
  mobileLayout: [["drawer", "Side drawer"], ["fullscreen", "Full screen"], ["dropdown", "Under the header"]],
  dock: [["off", "Off"], ["phone", "Phones"], ["tablet", "Phones & tablets"], ["always", "All screens"]],
  dockStyle: [["bar", "Bar along the edge"], ["floating", "Floating panel"]],
  dockBackground: [["solid", "Solid"], ["glass", "Frosted Glass"], ["brand", "Brand colour"], ["dark", "Dark"]],
  dockLabels: [["below", "Icon and label"], ["icons", "Icons only"], ["text", "Labels only"]],
  dockMenu: [["dock", "In the dock"], ["both", "Dock and header"], ["header", "Header only"]],
  dockAction: [["none", "None"], ["button", "Header button"], ["phone", "Call"]],
  dockItems: [["3", "3"], ["4", "4"], ["5", "5"]],
};

const GLASS_DEFAULTS = { opacity: 78, blur: 12, saturation: 140, borderOpacity: 35 } as const;

export const isGlassAppearance = (a: string | null | undefined): boolean =>
  a === "translucent" || a === "glass" || a === "dark-glass";

export const isOpaqueAppearance = (a: string | null | undefined): boolean =>
  a === "solid" || a === "translucent" || a === "brand" || a === "dark" || a === "glass" || a === "dark-glass" || a === "gradient";

function clamp(n: unknown, min: number, max: number): number | undefined {
  if (typeof n !== "number" || !Number.isFinite(n)) return undefined;
  return Math.min(max, Math.max(min, Math.round(n)));
}

/** Parses a stored value; unknown options and values are dropped (they inherit the Header Style). */
export function toHeaderDesign(raw: unknown): HeaderDesign {
  const base = parseChoices(raw, HEADER_CHOICES, ["hideOnScroll", "glassTransition", "dockHideOnScroll"]) as HeaderDesign;
  let source: Record<string, unknown> = {};
  if (typeof raw === "string") {
    try {
      const parsed = raw.trim() ? JSON.parse(raw) : null;
      if (parsed && typeof parsed === "object" && !Array.isArray(parsed)) source = parsed as Record<string, unknown>;
    } catch {
      source = {};
    }
  } else if (raw && typeof raw === "object" && !Array.isArray(raw)) {
    source = raw as Record<string, unknown>;
  }

  const opacity = clamp(source.glassOpacity, 20, 100);
  const blur = clamp(source.glassBlur, 0, 40);
  const saturation = clamp(source.glassSaturation, 50, 200);
  const borderOpacity = clamp(source.glassBorderOpacity, 0, 100);
  return {
    ...base,
    ...(opacity != null ? { glassOpacity: opacity } : {}),
    ...(blur != null ? { glassBlur: blur } : {}),
    ...(saturation != null ? { glassSaturation: saturation } : {}),
    ...(borderOpacity != null ? { glassBorderOpacity: borderOpacity } : {}),
  };
}

/** Sets or clears (null = Default) one option. */
export function setHeaderOption<K extends keyof HeaderDesign>(design: HeaderDesign, key: K, value: HeaderDesign[K] | null): HeaderDesign {
  return setChoice(design as ChoiceValue, key, value as string | boolean | number | null) as HeaderDesign;
}

/** True when nothing is chosen (the Header Style applies as designed). */
export const isEmptyDesign = (design: HeaderDesign): boolean => Object.keys(design).length === 0;

/** Effective glass numbers for the editor sliders (defaults when unset). */
export function glassSettings(design: HeaderDesign): { opacity: number; blur: number; saturation: number; borderOpacity: number } {
  return {
    opacity: design.glassOpacity ?? GLASS_DEFAULTS.opacity,
    blur: design.glassBlur ?? GLASS_DEFAULTS.blur,
    saturation: design.glassSaturation ?? GLASS_DEFAULTS.saturation,
    borderOpacity: design.glassBorderOpacity ?? GLASS_DEFAULTS.borderOpacity,
  };
}

/** What each option inherits from a Header Style, shown on the Default tile. */
export function presetDefault(variant: string | undefined, option: keyof HeaderDesign): string {
  const floating = variant === "floating";
  const overlay = variant === "overlay";
  switch (option) {
    case "width": return "Wide";
    case "height": return variant === "minimal" ? "Compact" : "Standard";
    case "paddingX": case "menuGap": return "Standard";
    case "paddingY": return "None";
    case "logoPosition": return "Left";
    case "menuAlign": return variant === "centered" ? "Centre" : "Right";
    case "ctaPosition": return "At the end";
    case "background": return overlay ? "Transparent over Hero" : "Solid";
    case "borderPosition": return floating ? "All around" : overlay ? "Bottom (after scrolling)" : "Bottom";
    case "borderWidth": return "Thin";
    case "radius": return floating ? "Large" : "Square";
    case "shadow": return floating ? "Soft" : "None";
    case "offset": return floating ? "Medium" : "None";
    case "scrollBackground": return overlay ? "Solid on scroll" : "Keep same appearance";
    case "scrolledAppearance": return "Solid";
    case "mobileLayout": return "Side drawer";
    case "hideOnScroll": return "Off";
    case "glassOpacity": return `${GLASS_DEFAULTS.opacity}%`;
    case "glassBlur": return `${GLASS_DEFAULTS.blur}px`;
    case "glassSaturation": return `${GLASS_DEFAULTS.saturation}%`;
    case "glassBorderOpacity": return `${GLASS_DEFAULTS.borderOpacity}%`;
    case "glassTransition": return "Off";
    case "dock": return "Off";
    case "dockStyle": return "Bar along the edge";
    case "dockBackground": return "Solid";
    case "dockLabels": return "Icon and label";
    case "dockMenu": return "In the dock";
    case "dockAction": return "None";
    case "dockItems": return "4";
    case "dockHideOnScroll": return "Off";
    default: return "Default";
  }
}
