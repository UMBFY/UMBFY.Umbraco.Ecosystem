import { UMBFY_VARIANTS } from "./variants.generated.js";

export type VariantLayout = "stack" | "center" | "split-left" | "split-right" | "grid" | "background" | "compact" | "statement" | "showcase" | "form";

export interface VariantDescription {
  id: string;
  name: string;
  description: string;
  layout: VariantLayout;
}

/** Schematic used by the picker thumbnail, derived from the variant id. */
export function layoutFor(id: string): VariantLayout {
  if (id === "showcase") return "showcase";
  if (id === "split-form") return "form";
  if (/background|campaign/.test(id)) return "background";
  if (id === "agency") return "statement";
  if (/^(split-right|image-left)$/.test(id)) return "split-right";
  if (/^(split-left|image-right|split|image-side|horizontal)$/.test(id)) return "split-left";
  if (/center|centered/.test(id)) return "center";
  if (/compact|minimal|simple/.test(id)) return "compact";
  if (/grid|bordered|icon-top|icon-left|standard|image-top|featured|multi-column|cards|carousel|corporate|product/.test(id)) return "grid";
  return "stack";
}

/** Friendly name/description for a variant id (falls back to a humanised id). */
export function describeVariant(id: string): VariantDescription {
  const known = UMBFY_VARIANTS[id];
  const name = known?.name ?? id.replace(/[-_]+/g, " ").replace(/^\w/, (c) => c.toUpperCase());
  return { id, name, description: known?.description ?? "", layout: layoutFor(id) };
}
