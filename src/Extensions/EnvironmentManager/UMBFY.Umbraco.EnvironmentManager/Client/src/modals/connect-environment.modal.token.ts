import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export type ConnectEnvironmentModalData = {
  /** "paste" redeems a code from another site; "share" issues one for this site. */
  mode?: "paste" | "share";
};

export type ConnectEnvironmentModalValue = {
  connected: boolean;
  environmentId?: string;
  /** True when the user only generated a code for another site to redeem. */
  sharedCode?: boolean;
};

export const UMBFY_EM_CONNECT_ENVIRONMENT_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.ConnectEnvironment";

export const UMBFY_EM_CONNECT_ENVIRONMENT_MODAL = new UmbModalToken<
  ConnectEnvironmentModalData,
  ConnectEnvironmentModalValue
>(UMBFY_EM_CONNECT_ENVIRONMENT_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "medium",
  },
});
