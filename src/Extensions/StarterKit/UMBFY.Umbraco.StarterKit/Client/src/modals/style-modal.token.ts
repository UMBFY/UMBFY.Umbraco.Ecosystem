import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { UmbPropertyTypeModel } from "@umbraco-cms/backoffice/content-type";
import type { DesignPalette } from "../api/design.api.js";

/** One sidebar group: a title and the theme or element fields it holds, in order. */
export interface StyleModalGroup {
  alias: string;
  title: string;
  properties: UmbPropertyTypeModel[];
}

/** A style opened from a library (0.105): the base style or a named one, its fields and what the preview needs. */
export interface StyleModalData {
  kind: string;
  headline: string;
  /** The name a named style carries; the base style has none to edit. */
  name?: string;
  description?: string;
  isBase: boolean;
  isNew: boolean;
  groups: StyleModalGroup[];
  /** The style's values by field alias. */
  values: Record<string, unknown>;
  /** Field alias → role, so the preview reads every style the same way. */
  roles: Record<string, string>;
  /** The base style's settings by role, which a named style follows where it leaves a setting empty. */
  inherited: Record<string, unknown>;
  /** The theme's own colours, so the colour fields offer them as swatches. Not written back. */
  context: Record<string, unknown>;
  palette?: DesignPalette;
  readonly?: boolean;
  /**
   * A fixed style (a Headings role): its name is the role, so there is no name to edit, and removing it resets the
   * role to the base. `roleLabel` and `roleGroup` say which role it is, for the preview.
   */
  role?: { id: string; label: string; group: string };
  /** The theme's base text size in px, which heading sizes are a scale of. */
  baseSize?: number;
  /** Every role as the base draws it, for the Base heading's preview. */
  roleList?: { id: string; label: string; group: string }[];
}

export type StyleModalAction = "save" | "delete" | "duplicate";

export interface StyleModalValue {
  action: StyleModalAction;
  name: string;
  values: Record<string, unknown>;
}

export const UMBFY_STYLE_MODAL_ALIAS = "Umbfy.StarterKit.Modal.Style";

export const UMBFY_STYLE_MODAL = new UmbModalToken<StyleModalData, StyleModalValue>(UMBFY_STYLE_MODAL_ALIAS, {
  modal: { type: "sidebar", size: "large" },
});
