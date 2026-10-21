import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export type SetupWizardModalData = {
  /** Optional starting step index (0-based). */
  startStep?: number;
};

export type SetupWizardModalValue = {
  completed: boolean;
};

export const UMBFY_EM_SETUP_WIZARD_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.SetupWizard";

export const UMBFY_EM_SETUP_WIZARD_MODAL = new UmbModalToken<SetupWizardModalData, SetupWizardModalValue>(
  UMBFY_EM_SETUP_WIZARD_MODAL_ALIAS,
  {
    modal: {
      type: "sidebar",
      size: "large",
    },
  },
);
