import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export type EmSettingsModalData = {
  initialTab?: "general" | "security" | "licensing" | "help";
};

export type EmSettingsModalValue = {
  closed: boolean;
};

export const UMBFY_EM_SETTINGS_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.Settings";

export const UMBFY_EM_SETTINGS_MODAL = new UmbModalToken<EmSettingsModalData, EmSettingsModalValue>(
  UMBFY_EM_SETTINGS_MODAL_ALIAS,
  {
    modal: {
      type: "sidebar",
      size: "large",
    },
  },
);
