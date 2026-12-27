import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { UMBFY_EM_DEPLOY_ITEM_MODAL } from "../modals/deploy-item.modal.token.js";
import type { DeployItem } from "../ui/deploy-item.js";

export type DeployActionMeta = {
  icon: string;
  label: string;
  additionalOptions: boolean;
  direction: DeployItem["direction"];
};

/** Opens the deploy screen for the item it was picked on. */
export class UmbfyEmDeployAction extends UmbEntityActionBase<DeployActionMeta> {
  override async execute(): Promise<void> {
    const localize = new UmbLocalizationController(this);
    const item: DeployItem = {
      direction: this.args.meta.direction,
      entityType: this.args.entityType as DeployItem["entityType"],
      key: this.args.unique,
      name: localize.term(`environmentManager_deployThis_${this.args.entityType}`),
    };
    try {
      await umbOpenModal(this, UMBFY_EM_DEPLOY_ITEM_MODAL, { data: { item } });
    } catch {
      /* closed */
    }
  }
}

export { UmbfyEmDeployAction as api };
