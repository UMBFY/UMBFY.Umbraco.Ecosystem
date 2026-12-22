import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

/** The palette a sidebar opens on (0.105). Ready palettes are shown read-only; the theme's own can be edited. */
export interface PaletteModalData {
  palette: { id?: string; name: string; mood?: string; values: Record<string, string> };
  builtIn: boolean;
  /** A palette not saved yet: "Save" adds it to the theme's palettes. */
  isNew: boolean;
  /** The theme uses this palette now. */
  inUse: boolean;
  readonly?: boolean;
}

/** What the editor chose: use the colours on the theme, save the palette, both, copy a ready one, or delete. */
export type PaletteModalAction = "use" | "save" | "save-use" | "copy" | "delete";

export interface PaletteModalValue {
  action: PaletteModalAction;
  name: string;
  values: Record<string, string>;
}

export const UMBFY_PALETTE_MODAL_ALIAS = "Umbfy.StarterKit.Modal.Palette";

export const UMBFY_PALETTE_MODAL = new UmbModalToken<PaletteModalData, PaletteModalValue>(UMBFY_PALETTE_MODAL_ALIAS, {
  modal: { type: "sidebar", size: "medium" },
});
