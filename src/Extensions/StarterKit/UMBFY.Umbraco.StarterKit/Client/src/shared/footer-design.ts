/** Footer Design model (mirrors SiteBuilder/Footers/FooterDesign.cs). */

import type { ChoiceCatalog } from "./choices.js";

/** Every choice with its label. Must match FooterDesign.Choices on the server. */
export const FOOTER_CHOICES: ChoiceCatalog = {
  columns: [["2", "2"], ["3", "3"], ["4", "4"], ["5", "5"]],
  columnGap: [["tight", "Tight"], ["standard", "Standard"], ["loose", "Loose"]],
  width: [["standard", "Standard"], ["wide", "Wide"], ["full", "Full width"]],
  spacing: [["compact", "Compact"], ["standard", "Standard"], ["spacious", "Spacious"]],
  background: [["dark", "Dark"], ["light", "Light"], ["subtle", "Soft grey"], ["brand", "Brand colour"]],
  text: [["soft", "Soft"], ["standard", "Standard"], ["strong", "Strong"]],
  divider: [["none", "None"], ["line", "Line"], ["thick", "Thick line"], ["dashed", "Dashed"]],
  border: [["none", "None"], ["line", "Line"], ["accent", "Brand-coloured"]],
  shape: [["square", "Edge to edge"], ["rounded", "Rounded top"], ["floating", "Floating card"]],
  headings: [["caps", "Small capitals"], ["plain", "Plain"], ["large", "Large"]],
  cta: [["band", "Band"], ["card", "Card"], ["brand", "Brand colour"], ["inline", "Big statement"]],
  social: [["outline", "Outline"], ["filled", "Filled"], ["text", "Text only"]],
  stacking: [["stack", "One per row"], ["two", "Two per row"], ["center", "Centred"]],
  logo: [["original", "Its own colours"], ["white", "White"]],
};

/** What Default means for each option (the Footer Style decides where it differs). */
export function footerDefault(option: string): string {
  switch (option) {
    case "columns": return "Automatic";
    case "columnGap": case "spacing": case "text": return "Standard";
    case "width": return "Wide";
    case "background": return "Dark";
    case "divider": return "Line";
    case "border": return "None";
    case "shape": return "Edge to edge";
    case "headings": return "Small capitals";
    case "cta": return "Band (Agency: big statement)";
    case "social": return "Outline";
    case "stacking": return "Automatic";
    case "logo": return "Automatic";
    default: return "Default";
  }
}
