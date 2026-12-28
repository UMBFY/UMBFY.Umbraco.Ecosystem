import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { FieldContext } from "./property-discussion.model.js";
export const PROPERTY_DISCUSSION_MODAL_ALIAS = "UMBFY.Collaboration.PropertyDiscussionModal";
export const PROPERTY_DISCUSSION_MODAL = new UmbModalToken<FieldContext, { updated: boolean }>(
  PROPERTY_DISCUSSION_MODAL_ALIAS, { modal: { type: "sidebar", size: "medium" } });
