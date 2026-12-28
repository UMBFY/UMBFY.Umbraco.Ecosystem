/** Menu Design model (mirrors SiteBuilder/Menus/MenuDesign.cs). */

import type { ChoiceCatalog } from "./choices.js";

/** Every choice with its label. Must match MenuDesign.Choices on the server. */
export const MENU_CHOICES: ChoiceCatalog = {
  preset: [["compact", "Compact"], ["spacious", "Spacious"], ["rounded", "Rounded"], ["bordered", "Bordered"], ["floating", "Floating"], ["minimal", "Minimal"]],
  width: [["narrow", "Narrow"], ["standard", "Standard"], ["wide", "Wide"]],
  padding: [["tight", "Tight"], ["standard", "Standard"], ["roomy", "Roomy"]],
  itemGap: [["tight", "Tight"], ["standard", "Standard"], ["loose", "Loose"]],
  background: [["surface", "Light"], ["subtle", "Soft grey"], ["brand", "Brand colour"], ["dark", "Dark"]],
  border: [["none", "None"], ["thin", "Thin"], ["accent", "Brand-coloured top"]],
  radius: [["none", "Square"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]],
  shadow: [["none", "None"], ["subtle", "Subtle"], ["soft", "Soft"], ["elevated", "Elevated"], ["floating", "Floating"]],
  iconSpacing: [["tight", "Tight"], ["standard", "Standard"], ["loose", "Loose"]],
  hover: [["tint", "Tinted background"], ["underline", "Underline"], ["accent", "Side bar"], ["text", "Colour only"]],
  active: [["bold", "Bold"], ["underline", "Underline"], ["tint", "Tinted background"], ["accent", "Side bar"]],
  animation: [["none", "None"], ["fade", "Fade"], ["slide", "Slide"], ["scale", "Grow"]],
};

/** What Default means: the preset's value, or the website theme's. */
export function menuDefault(preset: string | undefined, option: string): string {
  const p = preset ?? "";
  switch (option) {
    case "preset": return "Theme";
    case "width": return p === "compact" ? "Narrow" : p === "spacious" ? "Wide" : "Standard";
    case "padding": case "itemGap": return p === "compact" ? "Tight" : p === "spacious" ? "Roomy" : "Standard";
    case "background": return "Light";
    case "border": return p === "minimal" || p === "floating" ? "None" : "Thin";
    case "radius": return p === "rounded" ? "Large" : p === "bordered" ? "Small" : p === "floating" ? "Medium" : "From the theme";
    case "shadow": return p === "bordered" || p === "minimal" ? "None" : p === "floating" ? "Floating" : "From the theme";
    case "iconSpacing": return "Standard";
    case "hover": return p === "rounded" ? "Tinted background" : p === "minimal" ? "Underline" : "Colour only";
    case "active": return "Underline";
    case "animation": return p === "floating" ? "Slide" : "Slide (subtle)";
    default: return "Default";
  }
}
