import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export type SafeDeleteConfirmModalData = {
  unique: string;
  entityType?: string;
  targetKind: "content" | "media";
  itemName?: string;
};

export type SafeDeleteConfirmModalValue = {
  confirmed: boolean;
};

export const UMBFY_SAFE_DELETE_CONFIRM_MODAL = new UmbModalToken<
  SafeDeleteConfirmModalData,
  SafeDeleteConfirmModalValue
>("UMBFY.ContentGuard.Modal.SafeDeleteConfirm", {
  modal: {
    type: "dialog",
    size: "medium",
  },
});
