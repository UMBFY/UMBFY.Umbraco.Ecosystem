import { UmbTrashEntityAction } from "@umbraco-cms/backoffice/recycle-bin";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMBFY_SAFE_DELETE_CONFIRM_MODAL } from "../modals/safe-delete-confirm-modal.token.js";
import { resolveTargetKind } from "../api/safe-delete.api.js";

/**
 * Trash entity action that shows Content Guard Safe Delete impact before recycling.
 */
export class ContentGuardSafeDeleteTrashEntityAction extends UmbTrashEntityAction {
  protected override async _confirmTrash(item: { unique?: string; entityType?: string; name?: string }): Promise<void> {
    const unique = item.unique ?? this.args.unique;
    if (!unique) {
      throw new Error("Cannot trash an item without a unique identifier.");
    }

    await umbOpenModal(this, UMBFY_SAFE_DELETE_CONFIRM_MODAL, {
      data: {
        unique: String(unique),
        entityType: item.entityType ?? this.args.entityType,
        targetKind: resolveTargetKind(item.entityType ?? this.args.entityType),
        itemName: item.name,
      },
    });
  }
}

export { ContentGuardSafeDeleteTrashEntityAction as api };
