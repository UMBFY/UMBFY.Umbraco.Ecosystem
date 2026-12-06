/**
 * The Property Rules tab on the Document Type editor.
 *
 * Element Types are Document Types with `isElement`, so one workspace alias covers both and
 * the acceptance scenario's Journey Card element type needs no separate manifest. The
 * package deliberately adds no top-level backoffice section: rules belong with the content
 * type they are about.
 */

import { UMB_DOCUMENT_TYPE_WORKSPACE_ALIAS } from "@umbraco-cms/backoffice/document-type";
import { UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "workspaceView",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.WorkspaceView.DocumentTypeRules`,
    name: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX} Document Type Rules Workspace View`,
    element: () => import("./rule-list.element.js"),
    weight: 50,
    meta: {
      label: "#umbfyPropertyRules_name",
      pathname: "property-rules",
      icon: "icon-settings-alt",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: UMB_DOCUMENT_TYPE_WORKSPACE_ALIAS,
      },
    ],
  },
];
