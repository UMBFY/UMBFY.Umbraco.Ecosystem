import type { BackgroundKind, BackgroundStyleValue } from "./contracts.js";

/**
 * Choices of the Background editor (0.77) as data, so the editor draws them and tests check them: the kinds of
 * background, gradient directions and overlay strengths. The stored value is unchanged (BackgroundStyleValue).
 */

type BackgroundKindChoice = { value: Exclude<BackgroundKind, "inherit" | "semantic">; label: string; help: string };

/**
 * Kinds offered as tiles (0.105): a block's colours come from its Section style, so its Background is only a
 * picture or a video; "inherit" is the Theme tile.
 */
export const BACKGROUND_KINDS: ReadonlyArray<BackgroundKindChoice> = [
  { value: "media", label: "Image", help: "Photo behind the text" },
  { value: "video", label: "Video", help: "Muted, looping film" },
];

/** Kinds from before 0.105: still rendered, and offered only on a block that already uses one. */
export const LEGACY_BACKGROUND_KINDS: ReadonlyArray<BackgroundKindChoice> = [
  { value: "scheme", label: "Colour", help: "Older setting" },
  { value: "gradient", label: "Gradient", help: "Older setting" },
  { value: "transparent", label: "None", help: "Older setting" },
  { value: "custom", label: "Custom", help: "Older setting" },
];

/** The tiles of Card Background: a card has no Section style to take a colour from, so colours are offered here. */
export const CARD_BACKGROUND_KINDS: ReadonlyArray<BackgroundKindChoice> = [
  { value: "scheme", label: "Colour scheme", help: "With matching text" },
  { value: "custom", label: "Custom colour", help: "Any colour" },
  { value: "gradient", label: "Gradient", help: "Between two schemes" },
  ...BACKGROUND_KINDS,
];

/** The tiles a block's Background shows: Image and Video, plus the older kind it already uses, if any. */
export function backgroundKindChoices(current: BackgroundKind | string | undefined): BackgroundKindChoice[] {
  const legacy = LEGACY_BACKGROUND_KINDS.find((k) => k.value === current);
  return legacy ? [...BACKGROUND_KINDS, legacy] : [...BACKGROUND_KINDS];
}

/** Linear gradient directions as CSS angles (0° points up), drawn as arrows. */
export const GRADIENT_DIRECTIONS: ReadonlyArray<{ angle: number; arrow: string; label: string }> = [
  { angle: 0, arrow: "↑", label: "To top" },
  { angle: 45, arrow: "↗", label: "To top right" },
  { angle: 90, arrow: "→", label: "To right" },
  { angle: 135, arrow: "↘", label: "To bottom right" },
  { angle: 180, arrow: "↓", label: "To bottom" },
  { angle: 225, arrow: "↙", label: "To bottom left" },
  { angle: 270, arrow: "←", label: "To left" },
  { angle: 315, arrow: "↖", label: "To top left" },
];

/** Overlay strengths with names; 60% is where text stays readable on most photos. */
export const OVERLAY_STOPS: ReadonlyArray<{ value: number; label: string }> = [
  { value: 0, label: "None" },
  { value: 0.3, label: "Light" },
  { value: 0.6, label: "Medium" },
  { value: 0.8, label: "Strong" },
  { value: 0.95, label: "Max" },
];

/** Element type of the Hero content: the only block that puts its own photo or video behind the text. */
export const HERO_CONTENT_TYPE_KEY = "a1000001-0006-4000-8000-000000000001";

/**
 * Whether to offer the overlay for a photo or video from Content: on a Hero, or wherever a value already uses it
 * (so a setting is never hidden). Image backgrounds have their own overlay.
 */
/** Blocks that paint a brand band of their own when Background is left on Theme (umbfy-site.css). */
export const CTA_BANNER_CONTENT_TYPE_KEY = "a1000001-0007-4000-8000-000000000009";
export const NEWSLETTER_CONTENT_TYPE_KEY = "a1000001-0008-4000-8000-000000000022";

/**
 * What "Theme" means for this block's Background. Most blocks then show the page background; the CTA Banner,
 * and the Newsletter's Banner style, show the brand colour, unless a Section style with colours is picked.
 */
export function inheritDetail(contentTypeKey: string | undefined): string {
  switch (contentTypeKey?.toLowerCase()) {
    case CTA_BANNER_CONTENT_TYPE_KEY:
      return "Brand colour, or the Section style's";
    case NEWSLETTER_CONTENT_TYPE_KEY:
      return "Page background (Banner: brand colour)";
    default:
      return "Page background";
  }
}

export function showsContentOverlay(value: BackgroundStyleValue, contentTypeKey: string | undefined): boolean {
  if (value.kind === "media" || value.kind === "gradient") return false;
  if (contentTypeKey?.toLowerCase() === HERO_CONTENT_TYPE_KEY) return true;
  return (value.overlayOpacity ?? 0) > 0 || (value.kind !== "scheme" && !!value.schemeId);
}

/** Percentage text of an overlay strength. */
export const overlayText = (opacity: number) => `${Math.round(opacity * 100)}%`;

/** 0.105: how an image repeats, for a pattern or a small picture. Empty is no-repeat. */
export const BACKGROUND_REPEATS: ReadonlyArray<{ value: "no-repeat" | "repeat" | "repeat-x" | "repeat-y"; label: string }> = [
  { value: "no-repeat", label: "Once" },
  { value: "repeat", label: "Tile" },
  { value: "repeat-x", label: "Across" },
  { value: "repeat-y", label: "Down" },
];

const channels = (hex: string): number[] => {
  const h = hex.replace("#", "");
  const full = h.length === 3 ? h.split("").map((c) => c + c).join("") : h.slice(0, 6);
  return [0, 2, 4].map((i) => parseInt(full.slice(i, i + 2), 16));
};

const blend = (top: string, bottom: string, alpha: number): string =>
  `#${channels(top).map((c, i) => Math.round(c * alpha + channels(bottom)[i] * (1 - alpha)).toString(16).padStart(2, "0")).join("")}`;

export interface ImageReadability {
  /** Contrast of the text on the worst part of any photo, through the overlay as set. */
  ratio: number;
  pass: boolean;
  /** The weakest overlay that keeps the text readable on any photo, or undefined when no strength can. */
  needed?: number;
}

/**
 * Whether text stays readable on an image (0.105). The photo is unknown, so the check takes its worst case: white
 * under light text, black under dark text. Seen through the overlay, that must still give WCAG AA 4.5:1.
 */
export function imageReadability(
  text: string,
  overlay: string,
  opacity: number,
  contrast: (a: string, b: string) => number,
): ImageReadability {
  const light = contrast(text, "#000000") > contrast(text, "#ffffff");
  const worst = light ? "#ffffff" : "#000000";
  const ratio = contrast(text, blend(overlay, worst, Math.min(Math.max(opacity, 0), 1)));
  let needed: number | undefined;
  for (let a = 0; a <= 0.95 + 1e-9; a += 0.05) {
    if (contrast(text, blend(overlay, worst, a)) >= 4.5) {
      needed = Math.round(a * 100) / 100;
      break;
    }
  }

  return { ratio: Math.round(ratio * 10) / 10, pass: ratio >= 4.5, needed };
}
