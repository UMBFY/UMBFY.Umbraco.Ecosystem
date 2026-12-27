import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { DeployItem } from "../ui/deploy-item.js";

export const UMBFY_EM_DEPLOY_ITEM_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.DeployItem";

export const UMBFY_EM_DEPLOY_ITEM_MODAL = new UmbModalToken<{ item: DeployItem }, never>(UMBFY_EM_DEPLOY_ITEM_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "medium",
  },
});
