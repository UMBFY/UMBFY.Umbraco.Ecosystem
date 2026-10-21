import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { EnvironmentDto } from "../api/environments.api.js";

export type EnvironmentDetailsModalData = {
  environment: EnvironmentDto;
  initialTab?: "overview" | "connection" | "snapshots" | "drift" | "diagnostics";
};

export type EnvironmentDetailsModalValue = {
  action?: "edit" | "removed" | "refreshed";
};

export const UMBFY_EM_ENVIRONMENT_DETAILS_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.EnvironmentDetails";

export const UMBFY_EM_ENVIRONMENT_DETAILS_MODAL = new UmbModalToken<
  EnvironmentDetailsModalData,
  EnvironmentDetailsModalValue
>(UMBFY_EM_ENVIRONMENT_DETAILS_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "large",
  },
});
