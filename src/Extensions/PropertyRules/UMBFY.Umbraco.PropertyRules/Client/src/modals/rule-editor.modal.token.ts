/** Modal token for the rule editor, so the list can open it without importing the element. */

import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";

/** What the editor needs to open. */
export interface UmbfyRuleEditorModalData {
  /** The content type the rule belongs to. */
  readonly contentTypeKey: string;
  /** The rule to edit, or undefined to create one. */
  readonly ruleId?: string;
}

/** What the editor returns on submit. */
export interface UmbfyRuleEditorModalValue {
  /** The id of the rule that was saved. */
  readonly ruleId: string;
}

export const UMBFY_PROPERTY_RULES_RULE_EDITOR_MODAL = new UmbModalToken<
  UmbfyRuleEditorModalData,
  UmbfyRuleEditorModalValue
>(`${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.Modal.RuleEditor`, {
  modal: {
    type: "sidebar",
    size: "large",
  },
});
