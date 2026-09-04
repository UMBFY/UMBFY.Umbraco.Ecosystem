import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export type PublishGuardConfirmModalData = {
  unique: string;
  itemName?: string;
  cultures?: string[] | null;
};

export type PublishGuardConfirmModalValue = {
  confirmed: boolean;
};

export const UMBFY_PUBLISH_GUARD_CONFIRM_MODAL = new UmbModalToken<
  PublishGuardConfirmModalData,
  PublishGuardConfirmModalValue
>("UMBFY.ContentGuard.Modal.PublishGuardConfirm", {
  modal: {
    type: "dialog",
    size: "medium",
  },
});
