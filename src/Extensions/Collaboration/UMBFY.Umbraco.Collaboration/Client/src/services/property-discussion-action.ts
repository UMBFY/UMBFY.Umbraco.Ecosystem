import { UmbPropertyActionBase, type MetaPropertyActionDefaultKind } from "@umbraco-cms/backoffice/property-action";
import { UMB_PROPERTY_CONTEXT, UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { blockFromFieldAnchor } from "./property-discussion.model.js";
import { PROPERTY_DISCUSSION_MODAL } from "./property-discussion-modal.token.js";

export class PropertyDiscussionAction extends UmbPropertyActionBase<MetaPropertyActionDefaultKind> {
  override async execute(): Promise<void> {
    const [property, dataset, workspace] = await Promise.all([
      this.getContext(UMB_PROPERTY_CONTEXT), this.getContext(UMB_PROPERTY_DATASET_CONTEXT),
      this.getContext(UMB_ENTITY_WORKSPACE_CONTEXT),
    ]);
    const entityType = dataset?.getEntityType();
    const resourceKey = dataset?.getUnique();
    const alias = property?.getAlias();
    const variant = property?.getVariantId();
    if (!alias || !variant || variant.segment || !resourceKey ||
        (entityType !== "document" && entityType !== "media") ||
        workspace?.getUnique() !== resourceKey || workspace.getEntityType() !== entityType) {
      const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
      notifications?.peek("warning", { data: { message: "Field discussions require a saved top-level content or media property. Open the parent block editor for block discussions. Segmented fields are not supported." } });
      return;
    }

    try {
      await umbOpenModal(this, PROPERTY_DISCUSSION_MODAL, { data: {
        resourceKind: entityType === "document" ? "content" : "media",
        resourceKey, resourceName: dataset?.getName() ?? "Content item", alias, culture: variant.culture,
        blockKey: blockFromFieldAnchor(new URLSearchParams(location.hash.slice(1)), resourceKey, alias, variant.culture, variant.segment),
      } });
    } catch { /* Closing a native sidebar without changes is normal. */ }
  }
}
export { PropertyDiscussionAction as api };
