/** The rule editor modal. */

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";
import { UMBFY_PROPERTY_RULES_RULE_EDITOR_MODAL } from "./rule-editor.modal.token.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "modal",
    alias: UMBFY_PROPERTY_RULES_RULE_EDITOR_MODAL.toString(),
    name: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX} Rule Editor Modal`,
    element: () => import("./rule-editor.modal.element.js"),
  },
];
