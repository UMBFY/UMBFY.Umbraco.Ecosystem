import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { DeploymentDto } from "../api/deployments.api.js";

export type ActivityDetailsModalData = {
  deployment: DeploymentDto;
  sourceName: string;
  targetName: string;
};

export type ActivityDetailsModalValue = {
  closed: boolean;
};

export const UMBFY_EM_ACTIVITY_DETAILS_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.ActivityDetails";

export const UMBFY_EM_ACTIVITY_DETAILS_MODAL = new UmbModalToken<
  ActivityDetailsModalData,
  ActivityDetailsModalValue
>(UMBFY_EM_ACTIVITY_DETAILS_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "large",
  },
});
