import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

/** A value on the theme that a picked design or palette would replace or clear. */
export interface ReplacedField {
  alias: string;
  /** The field's name as the editor sees it on the theme. */
  label: string;
  /** The value it holds now, as text. */
  value: string;
  /** What the pick would put there, as text; empty when it clears the field. */
  next: string;
}

/** Fields listed together, under where their values come from. */
export interface ReplacedGroup {
  title: string;
  fields: ReplacedField[];
}

export interface ReplaceValuesModalData {
  /** Name of the picked design or palette. */
  name: string;
  groups: ReplacedGroup[];
}

export interface ReplaceValuesModalValue {
  /** What to do with the listed values. Closing the dialog submits nothing. */
  action: "keep" | "replace";
}

export const UMBFY_REPLACE_VALUES_MODAL_ALIAS = "Umbfy.StarterKit.Modal.ReplaceValues";

export const UMBFY_REPLACE_VALUES_MODAL = new UmbModalToken<ReplaceValuesModalData, ReplaceValuesModalValue>(
  UMBFY_REPLACE_VALUES_MODAL_ALIAS,
  { modal: { type: "dialog" } },
);
