import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export type LicenseActivateModalData = Record<string, never>;

export type LicenseActivateModalValue = {
  activated: boolean;
  message?: string;
};

export const UMBFY_EM_LICENSE_ACTIVATE_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.LicenseActivate";

export const UMBFY_EM_LICENSE_ACTIVATE_MODAL = new UmbModalToken<
  LicenseActivateModalData,
  LicenseActivateModalValue
>(UMBFY_EM_LICENSE_ACTIVATE_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "medium",
  },
});
