/** Component Design model (mirrors SiteBuilder/Design/ComponentDesign.cs). */

import type { ChoiceCatalog, ChoiceValue } from "./choices.js";

/** Style look shortcuts applied to panel / border / corners / shadow together. */
export type StyleLookId = "plain" | "card" | "elevated" | "inverted";

export interface StyleLook {
  id: StyleLookId;
  name: string;
  help: string;
  /** null clears the option (Default / inherit). */
  values: { preset: string | null; border: string | null; radius: string | null; shadow: string | null };
}

export const STYLE_LOOKS: readonly StyleLook[] = [
  { id: "plain", name: "Plain", help: "No panel", values: { preset: null, border: null, radius: null, shadow: null } },
  { id: "card", name: "Card", help: "Soft card", values: { preset: "card", border: null, radius: "medium", shadow: "soft" } },
  { id: "elevated", name: "Elevated", help: "Raised panel", values: { preset: "elevated", border: null, radius: "medium", shadow: "elevated" } },
  { id: "inverted", name: "Inverted", help: "Dark panel", values: { preset: "inverted", border: null, radius: "medium", shadow: null } },
];

const STYLE_KEYS = ["preset", "border", "radius", "shadow"] as const;

/** Which look matches the current value, or null when customised. */
export function matchStyleLook(value: ChoiceValue): StyleLookId | null {
  for (const look of STYLE_LOOKS) {
    if (STYLE_KEYS.every((key) => (value[key] ?? null) === look.values[key])) return look.id;
  }
  return null;
}

/** Every choice with its label. Must match ComponentDesign.Choices on the server. */
export const COMPONENT_CHOICES: ChoiceCatalog = {
  preset: [["card", "Card"], ["outlined", "Outlined"], ["elevated", "Elevated"], ["tinted", "Tinted"], ["inverted", "Dark panel"]],
  border: [["none", "None"], ["thin", "Thin"], ["strong", "Strong"], ["dashed", "Dashed"], ["accent", "Brand-coloured top"]],
  radius: [["none", "Square"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]],
  shadow: [["none", "None"], ["subtle", "Subtle"], ["soft", "Soft"], ["elevated", "Elevated"]],
  margin: [["none", "None"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]],
  density: [["compact", "Compact"], ["comfortable", "Comfortable"], ["spacious", "Spacious"]],
  columnGap: [["tight", "Tight"], ["standard", "Standard"], ["loose", "Loose"]],
  animation: [["none", "None"], ["fade", "Fade in"], ["slide-up", "Slide up"], ["slide-left", "Slide left"], ["slide-right", "Slide right"], ["scale", "Grow"], ["stagger", "Items one by one"]],
  duration: [["fast", "Fast"], ["normal", "Normal"], ["slow", "Slow"]],
  delay: [["none", "None"], ["short", "Short"], ["medium", "Medium"], ["long", "Long"]],
  easing: [["standard", "Standard"], ["smooth", "Smooth"], ["snappy", "Snappy"], ["gentle", "Gentle"]],
  trigger: [["scroll", "When scrolled into view"], ["load", "As the page opens"]],
  hover: [["lift", "Lift"], ["scale", "Grow slightly"], ["border", "Highlight border"], ["shadow", "Deeper shadow"], ["color", "Tint"]],
  overlap: [["previous", "Overlap the block above"], ["next", "Overlap the block below"], ["float", "Floating panel"]],
  overlapSize: [["small", "Small"], ["medium", "Medium"], ["large", "Large"]],
  overlapMobile: [["off", "Stack normally on phones"]],
  parallax: [["subtle", "Subtle"], ["medium", "Medium"], ["strong", "Strong"]],
};

/** Options that only apply with an overlap. */
export const OVERLAP_OPTIONS = ["overlapSize", "overlapMobile"] as const;

/** Options that only apply with an entrance animation. */
export const TIMING_OPTIONS = ["duration", "delay", "easing", "trigger"] as const;

/** What Default means for each option. */
export function componentDefault(option: string): string {
  switch (option) {
    case "preset": return "No panel";
    case "border": case "shadow": return "None";
    case "radius": return "Square";
    case "margin": return "None";
    case "density": case "columnGap": return "From the theme";
    case "animation": return "None";
    case "duration": return "Normal";
    case "delay": return "None";
    case "easing": return "From the theme";
    case "trigger": return "When scrolled into view";
    case "hover": return "None";
    case "overlap": return "Normal (in the page flow)";
    case "overlapSize": return "Medium";
    case "overlapMobile": return "Keep on phones";
    case "parallax": return "None";
    default: return "Default";
  }
}
