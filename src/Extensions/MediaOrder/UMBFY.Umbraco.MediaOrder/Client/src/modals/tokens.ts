import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { MediaBulkOperationResultDto } from "../api/media-order-api.js";

export const BULK_RENAME_MODAL_ALIAS = "Umbfy.MediaOrder.BulkRenameModal";
export const PREVIEW_MODAL_ALIAS = "Umbfy.MediaOrder.MediaPreviewModal";
export const FOLDER_IMPORT_MODAL_ALIAS = "Umbfy.MediaOrder.FolderImportModal";
export const REPLACE_FILE_MODAL_ALIAS = "Umbfy.MediaOrder.ReplaceFileModal";
export const SAVE_SEARCH_MODAL_ALIAS = "Umbfy.MediaOrder.SaveSearchModal";

export interface BulkRenameModalData {
  mediaKeys: string[];
}

export interface BulkRenameModalValue {
  result?: MediaBulkOperationResultDto;
}

export const UMBFY_BULK_RENAME_MODAL = new UmbModalToken<BulkRenameModalData, BulkRenameModalValue>(
  BULK_RENAME_MODAL_ALIAS,
  { modal: { type: "sidebar", size: "medium" } },
);

export interface FolderImportModalData {
  /** Pre-selected destination folder (null = Media root). */
  destinationKey?: string | null;
  destinationName?: string | null;
  /** Smart Media Picker: the editor may not change the destination configured on the property. */
  lockDestination?: boolean;
  /** The configured folder is off limits for this user, so one of their own folders is used. */
  destinationFallback?: boolean;
  /** Smart Media Picker: finish with "Use imported media" and return what was created. */
  selectionMode?: boolean;
  /** A folder already chosen elsewhere (e.g. dropped on a property); skips the selection step. */
  initialSelection?: import("../import/folder-selection.js").FolderSelection;
  includeRoot?: boolean;
  folderConflict?: import("../api/media-order-api.js").FolderConflictPolicy;
  fileConflict?: import("../api/media-order-api.js").FileConflictPolicy;
}

export interface FolderImportCreatedItem {
  mediaKey: string;
  mediaTypeAlias: string;
  mediaTypeKey?: string | null;
  name: string;
  path: string;
}

export interface FolderImportModalValue {
  operationKey?: string;
  /** Selection mode: created media in file order (only when the editor chose "Use imported media"). */
  created?: FolderImportCreatedItem[];
}

export const UMBFY_FOLDER_IMPORT_MODAL = new UmbModalToken<FolderImportModalData, FolderImportModalValue>(
  FOLDER_IMPORT_MODAL_ALIAS,
  { modal: { type: "sidebar", size: "large" } },
);

export interface ReplaceFileModalData {
  mediaKey: string;
  name: string;
}

export interface ReplaceFileModalValue {
  replaced: boolean;
}

export const UMBFY_REPLACE_FILE_MODAL = new UmbModalToken<ReplaceFileModalData, ReplaceFileModalValue>(
  REPLACE_FILE_MODAL_ALIAS,
  { modal: { type: "dialog" } },
);

export interface SaveSearchModalData {
  suggestedName?: string;
}

export interface SaveSearchModalValue {
  name: string;
}

export const UMBFY_SAVE_SEARCH_MODAL = new UmbModalToken<SaveSearchModalData, SaveSearchModalValue>(
  SAVE_SEARCH_MODAL_ALIAS,
  { modal: { type: "dialog" } },
);

export interface PreviewModalData {
  mediaKey: string;
}

export interface PreviewModalValue {
  favoriteChanged?: boolean;
}

export const UMBFY_PREVIEW_MODAL = new UmbModalToken<PreviewModalData, PreviewModalValue>(PREVIEW_MODAL_ALIAS, {
  modal: { type: "sidebar", size: "medium" },
});
