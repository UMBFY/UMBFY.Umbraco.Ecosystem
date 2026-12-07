import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMBFY_FOLDER_IMPORT_MODAL } from "../modals/tokens.js";
import { openCollectionsWith } from "../utils/navigation.js";

/** "Import folder…" on the Media root and on media folders: opens Smart Folder Import with that destination. */
export class UmbfyImportFolderEntityAction extends UmbEntityActionBase<never> {
  override async execute() {
    let value: { operationKey?: string } | undefined;
    try {
      value = await umbOpenModal(this, UMBFY_FOLDER_IMPORT_MODAL, {
        data: { destinationKey: this.args.unique ?? null },
      });
    } catch {
      return; // Closed.
    }
    if (value?.operationKey) {
      openCollectionsWith({ importOperationKey: value.operationKey }, "Imported media");
    }
  }
}

export { UmbfyImportFolderEntityAction as api };
