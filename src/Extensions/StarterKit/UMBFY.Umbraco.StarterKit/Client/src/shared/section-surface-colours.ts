import { contrastRatioExact, relativeLuminance, type DesignPalette, type DesignScheme } from "../api/design.api.js";
import { mix } from "./theme-swatches.js";
import type { Swatch } from "./visual-controls.js";

/** Keep the scale in step with SectionSurfaceColours.cs. Reuse the theme's shade mixer. */
export const SECTION_SHADE_STEPS = [
  [50, .95], [100, .9], [200, .7], [300, .4], [400, .2], [500, 0],
  [600, -.15], [700, -.3], [800, -.5], [900, -.7], [950, -.85],
] as const;

const HEX = /^#(?:[0-9a-f]{3}|[0-9a-f]{6})$/i;
const SCHEME = /^[a-z][a-z0-9-]{1,31}$/;

export function sectionHex(value: string): string | undefined {
  const hex = value.trim();
  if (!HEX.test(hex)) return undefined;
  return (hex.length === 4 ? "#" + hex.slice(1).split("").map((c) => c + c).join("") : hex).toUpperCase();
}

function baseColour(value: string): string | undefined {
  return sectionHex(value) ?? (SCHEME.test(value) ? value : undefined);
}

export function sectionSurfaceSelection(raw: string): { base: string; step: number } | undefined {
  const value = raw.trim().toLowerCase();
  const direct = baseColour(value);
  if (direct) return { base: direct, step: 500 };
  const parts = value.split(":");
  const base = baseColour(parts[1] ?? "");
  const step = Number(parts[2]);
  return parts.length === 3 && parts[0] === "shade" && base && /^\d+$/.test(parts[2]) &&
    SECTION_SHADE_STEPS.some(([n]) => n === step) ? { base, step } : undefined;
}

export function sectionShadeValue(base: string, step: number): string {
  return step === 500 ? base : `shade:${base}:${step}`;
}

export function sectionShadeSwatches(base: string, background: string): Swatch[] {
  return SECTION_SHADE_STEPS.map(([step, amount]) => {
    const hex = mix(background, amount).toUpperCase();
    return { value: sectionShadeValue(base, step), label: String(step), background: hex,
      description: `Shade ${step}, ${hex}` };
  });
}

function blend(a: string, b: string, t: number): string {
  return "#" + [1, 3, 5].map((i) => {
    const from = parseInt(a.slice(i, i + 2), 16);
    const to = parseInt(b.slice(i, i + 2), 16);
    const n = from + (to - from) * t;
    const lower = Math.floor(n);
    const rounded = n - lower === .5 ? lower + (lower % 2) : Math.round(n);
    return rounded.toString(16).padStart(2, "0");
  }).join("").toUpperCase();
}

function bestOn(background: string): string {
  return contrastRatioExact("#ffffff", background) >= contrastRatioExact("#000000", background) ? "#FFFFFF" : "#000000";
}

/** Same readable foreground algorithm as ColorMath.EnsureContrast, for the unsaved sidebar preview. */
function ensureContrast(foreground: string, background: string): string {
  if (contrastRatioExact(foreground, background) >= 4.5) return foreground;
  const target = bestOn(background);
  let low = 0, high = 1, best = target;
  for (let i = 0; i < 24; i++) {
    const mid = (low + high) / 2;
    const candidate = blend(foreground, target, mid);
    if (contrastRatioExact(candidate, background) >= 4.5) {
      best = candidate;
      high = mid;
    } else {
      low = mid;
    }
  }
  return best;
}

/** Resolve a raw surface for the live preview, retaining the existing scheme when it is selected directly. */
export function resolveSectionSurface(value: string, palette: DesignPalette | undefined): DesignScheme | undefined {
  const selected = sectionSurfaceSelection(value);
  if (!selected) return undefined;
  const scheme = palette?.schemes.find((s) => s.id === selected.base);
  if (scheme && selected.step === 500) return scheme;
  const base = sectionHex(selected.base) ?? scheme?.background;
  if (!base) return undefined;
  const background = sectionShadeSwatches(selected.base, base).find((s) => s.value === sectionShadeValue(selected.base, selected.step))!.background;
  const foreground = bestOn(background);
  const isDark = relativeLuminance(background) < .18;
  const themeLink = palette?.schemes.find((s) => s.id === "page")?.link;
  const link = themeLink && contrastRatioExact(themeLink, background) >= 4.5 ? themeLink : foreground;
  return {
    id: value, name: background, builtIn: false, background, foreground,
    muted: ensureContrast(blend(foreground, background, .3), background),
    link, border: blend(background, foreground, isDark ? .3 : .2), hover: blend(background, relativeLuminance(background) < .04 ? "#FFFFFF" : "#000000", .08), checks: [],
  };
}
