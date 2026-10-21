import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { EnvironmentDto } from "../api/environments.api.js";

export type EnvironmentFormModalData = {
  mode: "create" | "edit";
  environment?: EnvironmentDto | null;
};

export type EnvironmentFormModalValue = {
  saved: boolean;
  environmentId?: string;
};

export const UMBFY_EM_ENVIRONMENT_FORM_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.EnvironmentForm";

export const UMBFY_EM_ENVIRONMENT_FORM_MODAL = new UmbModalToken<
  EnvironmentFormModalData,
  EnvironmentFormModalValue
>(UMBFY_EM_ENVIRONMENT_FORM_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "medium",
  },
});
