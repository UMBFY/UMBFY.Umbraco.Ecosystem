import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_REQUEST_MODAL } from "../../modals/content-request.modal.token.js";

/** "Ask Content Studio" in the menu of a page. */
export class ContentStudioRequestEntityAction extends UmbEntityActionBase<never> {
  override async execute(): Promise<void> {
    if (!this.args.unique) return;
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_REQUEST_MODAL, { data: { contentKey: this.args.unique } })
      .onSubmit()
      .catch(() => undefined);
  }
}

export { ContentStudioRequestEntityAction as api };
