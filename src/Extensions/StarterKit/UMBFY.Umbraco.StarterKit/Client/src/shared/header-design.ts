/** Header Design model (mirrors SiteBuilder/Header/HeaderDesign.cs) and pure helpers. */

export interface HeaderDesign {
  width?: "standard" | "wide" | "full" | null;
  height?: "compact" | "standard" | "tall" | null;
  paddingX?: "tight" | "standard" | "roomy" | null;
  paddingY?: "none" | "small" | "medium" | null;
  logoPosition?: "start" | "center" | null;
  menuAlign?: "start" | "center" | "end" | null;
  menuGap?: "tight" | "standard" | "loose" | null;
  ctaPosition?: "end" | "menu" | "hidden" | null;
  background?: "solid" | "translucent" | "transparent" | "brand" | "dark" | null;
  borderPosition?: "none" | "bottom" | "top" | "both" | "around" | null;
  borderWidth?: "thin" | "medium" | "thick" | null;
  radius?: "none" | "small" | "medium" | "large" | "pill" | null;
  shadow?: "none" | "subtle" | "soft" | "elevated" | "floating" | null;
  offset?: "none" | "small" | "medium" | "large" | null;
  hideOnScroll?: boolean | null;
  scrollBackground?: "none" | "solid" | "elevate" | null;
  mobileLayout?: "drawer" | "fullscreen" | "dropdown" | null;
}

export type HeaderOption = Exclude<keyof HeaderDesign, "hideOnScroll">;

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
  background: [["solid", "Solid"], ["translucent", "Frosted"], ["transparent", "Transparent"], ["brand", "Brand colour"], ["dark", "Dark"]],
  borderPosition: [["none", "None"], ["bottom", "Bottom"], ["top", "Top"], ["both", "Top & bottom"], ["around", "All around"]],
  borderWidth: [["thin", "Thin"], ["medium", "Medium"], ["thick", "Thick"]],
  radius: [["none", "Square"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"], ["pill", "Pill"]],
  shadow: [["none", "None"], ["subtle", "Subtle"], ["soft", "Soft"], ["elevated", "Elevated"], ["floating", "Floating"]],
  offset: [["none", "None"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]],
  scrollBackground: [["none", "No change"], ["solid", "Solid"], ["elevate", "Add shadow"]],
  mobileLayout: [["drawer", "Side drawer"], ["fullscreen", "Full screen"], ["dropdown", "Under the header"]],
};

/** Parses a stored value; unknown options and values are dropped (they inherit the Header Style). */
export function toHeaderDesign(raw: unknown): HeaderDesign {
  let value: unknown = raw;
  if (typeof raw === "string") {
    try {
      value = raw.trim() ? JSON.parse(raw) : null;
    } catch {
      value = null;
    }
  }

  const source = (value && typeof value === "object" && !Array.isArray(value) ? value : {}) as Record<string, unknown>;
  const design: HeaderDesign = {};
  for (const [option, choices] of Object.entries(HEADER_CHOICES) as Array<[HeaderOption, ReadonlyArray<readonly [string, string]>]>) {
    const v = source[option];
    if (typeof v === "string" && choices.some(([id]) => id === v)) (design as Record<string, unknown>)[option] = v;
  }

  if (typeof source.hideOnScroll === "boolean") design.hideOnScroll = source.hideOnScroll;
  return design;
}

/** Sets or clears (null = Default) one option. */
export function setHeaderOption<K extends keyof HeaderDesign>(design: HeaderDesign, key: K, value: HeaderDesign[K] | null): HeaderDesign {
  const next = { ...design };
  if (value == null) delete next[key];
  else next[key] = value;
  return next;
}

/** True when nothing is chosen (the Header Style applies as designed). */
export const isEmptyDesign = (design: HeaderDesign): boolean => Object.keys(design).length === 0;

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
    case "scrollBackground": return overlay ? "Solid" : "No change";
    case "mobileLayout": return "Side drawer";
    case "hideOnScroll": return "Off";
    default: return "Default";
  }
}
