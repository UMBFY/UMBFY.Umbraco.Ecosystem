import type { BackgroundKind, BackgroundStyleValue } from "./contracts.js";

/**
 * Choices of the Background editor (0.77) as data, so the editor draws them and tests check them: the kinds of
 * background, gradient directions and overlay strengths. The stored value is unchanged (BackgroundStyleValue).
 */

/** Kinds offered as tiles; "inherit" is the Default tile and "semantic" only shows for older values. */
export const BACKGROUND_KINDS: ReadonlyArray<{ value: Exclude<BackgroundKind, "inherit" | "semantic">; label: string; help: string }> = [
  { value: "scheme", label: "Colour", help: "Theme colours, text matches" },
  { value: "gradient", label: "Gradient", help: "Blend of two colours" },
  { value: "media", label: "Image", help: "Photo behind the text" },
  { value: "transparent", label: "None", help: "See-through" },
  { value: "custom", label: "Custom", help: "Any colour (advanced)" },
];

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
export function showsContentOverlay(value: BackgroundStyleValue, contentTypeKey: string | undefined): boolean {
  if (value.kind === "media" || value.kind === "gradient") return false;
  if (contentTypeKey?.toLowerCase() === HERO_CONTENT_TYPE_KEY) return true;
  return (value.overlayOpacity ?? 0) > 0 || (value.kind !== "scheme" && !!value.schemeId);
}

/** Percentage text of an overlay strength. */
export const overlayText = (opacity: number) => `${Math.round(opacity * 100)}%`;
