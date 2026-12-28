import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { ResourceKind } from "./discussions-api.js";

export interface DiscussionCreateData {
  resource: { kind: ResourceKind; key: string };
  initialCulture?: string | null;
}
export interface DiscussionCreateValue { threadKey: string; resourceCulture?: string | null }

export const DISCUSSION_CREATE_MODAL_ALIAS = "UMBFY.Collaboration.CreateDiscussion";
export const DISCUSSION_CREATE_MODAL = new UmbModalToken<DiscussionCreateData, DiscussionCreateValue>(
  DISCUSSION_CREATE_MODAL_ALIAS, { modal: { type: "sidebar", size: "medium" } });
