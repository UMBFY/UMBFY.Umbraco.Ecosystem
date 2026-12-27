import { UmbConditionBase } from "@umbraco-cms/backoffice/extension-registry";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import type { UmbConditionConfigBase, UmbConditionControllerArguments, UmbExtensionCondition } from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { canDeploy } from "../ui/deploy-item.js";

/**
 * Whether the user may deploy: with the permission, or as an administrator, as the server has it. Umbraco's own
 * permission condition does not count administrators.
 */
export class UmbfyEmCanDeployCondition extends UmbConditionBase<UmbConditionConfigBase> implements UmbExtensionCondition {
  constructor(host: UmbControllerHost, args: UmbConditionControllerArguments<UmbConditionConfigBase>) {
    super(host, args);
    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
      this.observe(context?.currentUser, (user) => (this.permitted = canDeploy(user)), "umbfyEmCanDeploy");
    });
  }
}

export { UmbfyEmCanDeployCondition as api };
