/** Runtime manifests: one per workspace kind that owns property data. */

import { UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";
import { UMB_BLOCK_WORKSPACE_ALIAS } from "@umbraco-cms/backoffice/block";
import { UMB_DOCUMENT_WORKSPACE_ALIAS } from "@umbraco-cms/backoffice/document";

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "workspaceContext",
    name: "UMBFY Property Rules Document Workspace Context",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.WorkspaceContext.Document`,
    api: () => import("./content-workspace.context.js"),
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: UMB_DOCUMENT_WORKSPACE_ALIAS,
      },
    ],
  },
  {
    type: "workspaceContext",
    name: "UMBFY Property Rules Block Workspace Context",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.WorkspaceContext.Block`,
    api: () => import("./block-workspace.context.js"),
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: UMB_BLOCK_WORKSPACE_ALIAS,
      },
    ],
  },
];
