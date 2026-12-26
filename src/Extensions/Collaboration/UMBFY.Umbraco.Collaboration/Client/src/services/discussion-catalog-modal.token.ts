import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { DiscussionTarget } from "./discussion-inbox.model.js";

export const DISCUSSION_CATALOG_MODAL_ALIAS = "UMBFY.Collaboration.DiscussionDetails";
export const DISCUSSION_CATALOG_MODAL = new UmbModalToken<DiscussionTarget, { updated: boolean }>(
  DISCUSSION_CATALOG_MODAL_ALIAS, { modal: { type: "sidebar", size: "medium" } });
