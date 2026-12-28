import { UmbEntityActionBase, UmbRequestReloadStructureForEntityEvent } from "@umbraco-cms/backoffice/entity-action";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UmbMediaItemRepository } from "@umbraco-cms/backoffice/media";
import { UMBFY_REPLACE_FILE_MODAL } from "../modals/tokens.js";

/** "Replace file…" on a media item: swaps the file and keeps the item. */
export class UmbfyReplaceFileEntityAction extends UmbEntityActionBase<never> {
  override async execute() {
    const unique = this.args.unique;
    if (!unique) return;

    let name = "media";
    try {
      const { data } = await new UmbMediaItemRepository(this).requestItems([unique]);
      const item = data?.[0] as { name?: string; variants?: Array<{ name: string }> } | undefined;
      name = item?.name ?? item?.variants?.[0]?.name ?? name;
    } catch {
      // Use the generic name.
    }

    try {
      const value = await umbOpenModal(this, UMBFY_REPLACE_FILE_MODAL, { data: { mediaKey: unique, name } });
      if (value?.replaced) {
        const events = await this.getContext(UMB_ACTION_EVENT_CONTEXT);
        events?.dispatchEvent(new UmbRequestReloadStructureForEntityEvent({ entityType: this.args.entityType, unique }));
      }
    } catch {
      // Closed.
    }
  }
}

export { UmbfyReplaceFileEntityAction as api };
