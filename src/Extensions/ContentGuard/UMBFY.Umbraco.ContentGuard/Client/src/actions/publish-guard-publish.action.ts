import { UmbContentPublishEntityAction } from "@umbraco-cms/backoffice/content";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMBFY_PUBLISH_GUARD_CONFIRM_MODAL } from "../modals/publish-guard-confirm-modal.token.js";
import {
  evaluatePublishGuard,
  publishGuardNeedsInterruption,
} from "../api/publish-guard.api.js";

/**
 * Document publish entity action that evaluates Publish Guard before the native publish flow.
 */
export class ContentGuardPublishGuardPublishEntityAction extends UmbContentPublishEntityAction {
  override async execute(): Promise<void> {
    const unique = this.args.unique;
    if (!unique) {
      throw new Error("Cannot publish an item without a unique identifier.");
    }

    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }

    const bulk = await evaluatePublishGuard(async () => auth.getOpenApiConfiguration(), [
      { sourceKey: String(unique), cultures: null },
    ]);
    const evaluation = bulk.targets[0];

    if (evaluation && publishGuardNeedsInterruption(evaluation.decision)) {
      await umbOpenModal(this, UMBFY_PUBLISH_GUARD_CONFIRM_MODAL, {
        data: {
          unique: String(unique),
          itemName: undefined,
          cultures: null,
        },
      });
    }

    await super.execute();
  }
}

export { ContentGuardPublishGuardPublishEntityAction as api };
