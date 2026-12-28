import { UmbBlockActionBase, UMB_BLOCK_ENTRY_CONTEXT, type MetaBlockActionDefaultKind } from "@umbraco-cms/backoffice/block";
import { UMB_PROPERTY_CONTEXT, UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { PROPERTY_DISCUSSION_MODAL } from "./property-discussion-modal.token.js";

/** Use the block's native entry context; do not derive its identity from a DOM preview or its position. */
export class BlockDiscussionAction extends UmbBlockActionBase<MetaBlockActionDefaultKind> {
  override async execute(): Promise<void> {
    try {
      const [entry, property, dataset, workspace] = await Promise.all([
        this.getContext(UMB_BLOCK_ENTRY_CONTEXT), this.getContext(UMB_PROPERTY_CONTEXT),
        this.getContext(UMB_PROPERTY_DATASET_CONTEXT), this.getContext(UMB_ENTITY_WORKSPACE_CONTEXT),
      ]);
      const blockKey = entry?.getContentKey();
      const entityType = dataset?.getEntityType();
      const resourceKey = dataset?.getUnique();
      const alias = property?.getAlias();
      const variant = property?.getVariantId();
      if (blockKey && alias && variant && !variant.segment && resourceKey &&
          (entityType === "document" || entityType === "media") &&
          workspace?.getUnique() === resourceKey && workspace.getEntityType() === entityType) {
        try {
          await umbOpenModal(this, PROPERTY_DISCUSSION_MODAL, { data: {
            resourceKind: entityType === "document" ? "content" : "media", resourceKey,
            resourceName: dataset?.getName() ?? "Content item", alias, culture: variant.culture, blockKey,
          } });
        } catch { /* Closing a native sidebar without changes is normal. */ }
        return;
      }
    } catch { /* A nested property editor can lack the document/media property context. */ }
    const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
    notifications?.peek("warning", { data: { message: "Open the saved parent Block Grid or Block List property to select a block for discussion." } });
  }
}
export { BlockDiscussionAction as api };
