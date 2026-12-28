import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS } from "../constants.js";
import type { ApplyConflictView } from "../api/content-studio-apply.api.js";

export type ApplyConfirmModalData = {
  proposalId: string;
  contentKey: string;
  culture: string;
  acceptedCount: number;
  conflicts: ApplyConflictView[];
  blockingReason?: string | null;
  workspaceDirty: boolean;
};

export type ApplyConfirmModalValue = {
  confirmed: boolean;
};

export const CONTENT_STUDIO_APPLY_CONFIRM_MODAL = new UmbModalToken<
  ApplyConfirmModalData,
  ApplyConfirmModalValue
>(CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS, {
  modal: {
    type: "dialog",
    size: "small",
  },
});
