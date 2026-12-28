import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

/** A field the picked design leaves empty and the theme holds a value in. */
export interface DesignSwitchField {
  alias: string;
  /** The field's name as the editor sees it on the theme. */
  label: string;
  /** The value it holds now, as text. */
  value: string;
}

export interface DesignSwitchModalData {
  /** Name of the picked design. */
  design: string;
  fields: DesignSwitchField[];
}

export interface DesignSwitchModalValue {
  /** What to do with the listed fields. Closing the dialog submits nothing. */
  action: "keep" | "clear";
}

export const UMBFY_DESIGN_SWITCH_MODAL_ALIAS = "Umbfy.StarterKit.Modal.DesignSwitch";

export const UMBFY_DESIGN_SWITCH_MODAL = new UmbModalToken<DesignSwitchModalData, DesignSwitchModalValue>(
  UMBFY_DESIGN_SWITCH_MODAL_ALIAS,
  { modal: { type: "dialog" } },
);
