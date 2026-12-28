import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import {
  UMB_MEDIA_ENTITY_TYPE,
  UMB_MEDIA_ROOT_ENTITY_TYPE,
  UMB_MEDIA_COLLECTION_ALIAS,
  UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS,
  UMB_MEDIA_TABLE_COLLECTION_VIEW_ALIAS,
} from "@umbraco-cms/backoffice/media";
import { UMB_COLLECTION_ALIAS_CONDITION } from "@umbraco-cms/backoffice/collection";
import { smartMediaPickerManifest } from "../smart-media-picker/manifest.js";

const MEDIA_PICKER_MODAL_ALIAS = "Umb.Modal.MediaPicker";
const MEDIA_SECTION_ALIAS = "Umb.Section.Media";

const mediaCollectionCondition = {
  alias: UMB_COLLECTION_ALIAS_CONDITION,
  match: UMB_MEDIA_COLLECTION_ALIAS,
} as const;

const mediaSectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: MEDIA_SECTION_ALIAS,
} as const;

export const onInit: UmbEntryPointOnInit = (_host, extensionRegistry) => {
  extensionRegistry.unregisterMany([
    UMB_MEDIA_COLLECTION_ALIAS,
    UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS,
    UMB_MEDIA_TABLE_COLLECTION_VIEW_ALIAS,
    MEDIA_PICKER_MODAL_ALIAS,
  ]);

  const replacements = [
    {
      type: "collection",
      alias: UMB_MEDIA_COLLECTION_ALIAS,
      name: "Media Order Collection",
      api: () => import("../collection/media-order-media-collection.context.js"),
      element: () => import("../collection/media-order-media-collection.element.js"),
      meta: {
        repositoryAlias: "Umb.Repository.MediaCollection",
      },
    },
    {
      type: "collectionView",
      alias: UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS,
      name: "Media Order Media Grid Collection View",
      element: () => import("../views/media-order-grid-collection-view.element.js"),
      weight: 300,
      meta: {
        label: "Grid",
        icon: "icon-grid",
        pathName: "grid",
      },
      conditions: [mediaCollectionCondition],
    },
    {
      type: "collectionView",
      alias: UMB_MEDIA_TABLE_COLLECTION_VIEW_ALIAS,
      name: "Media Order Media Table Collection View",
      element: () => import("../views/media-order-table-collection-view.element.js"),
      weight: 200,
      meta: {
        label: "Table",
        icon: "icon-table",
        pathName: "table",
      },
      conditions: [mediaCollectionCondition],
    },
    {
      type: "modal",
      alias: MEDIA_PICKER_MODAL_ALIAS,
      name: "Media Order Media Picker Modal",
      element: () => import("../modals/media-order-media-picker-modal.element.js"),
    },
    {
      type: "modal",
      alias: "Umbfy.MediaOrder.MediaPreviewModal",
      name: "Media Order Preview Modal",
      element: () => import("../modals/media-order-preview.modal.element.js"),
    },
    {
      type: "modal",
      alias: "Umbfy.MediaOrder.BulkRenameModal",
      name: "Media Order Bulk Rename Modal",
      element: () => import("../modals/media-order-bulk-rename.modal.element.js"),
    },
    {
      type: "modal",
      alias: "Umbfy.MediaOrder.FolderImportModal",
      name: "Media Order Folder Import Modal",
      element: () => import("../modals/media-order-folder-import.modal.element.js"),
    },
    {
      type: "modal",
      alias: "Umbfy.MediaOrder.SaveSearchModal",
      name: "Media Order Save Search Modal",
      element: () => import("../modals/media-order-save-search.modal.element.js"),
    },
    {
      type: "modal",
      alias: "Umbfy.MediaOrder.ReplaceFileModal",
      name: "Media Order Replace File Modal",
      element: () => import("../modals/media-order-replace-file.modal.element.js"),
    },
    {
      type: "entityAction",
      kind: "default",
      alias: "Umbfy.MediaOrder.EntityAction.ReplaceFile",
      name: "Media Order Replace File Entity Action",
      weight: 840,
      api: () => import("../entity-actions/replace-file.action.js"),
      forEntityTypes: [UMB_MEDIA_ENTITY_TYPE],
      meta: {
        icon: "icon-sync",
        label: "Replace file…",
      },
      conditions: [
        { alias: "Umb.Condition.SectionUserPermission", match: MEDIA_SECTION_ALIAS },
        { alias: "Umb.Condition.EntityIsNotTrashed" },
      ],
    },
    {
      type: "entityAction",
      kind: "default",
      alias: "Umbfy.MediaOrder.EntityAction.ImportFolder",
      name: "Media Order Import Folder Entity Action",
      weight: 850,
      api: () => import("../entity-actions/import-folder.action.js"),
      forEntityTypes: [UMB_MEDIA_ROOT_ENTITY_TYPE, UMB_MEDIA_ENTITY_TYPE],
      meta: {
        icon: "icon-folder",
        label: "Import folder…",
      },
      conditions: [{ alias: "Umb.Condition.SectionUserPermission", match: MEDIA_SECTION_ALIAS }],
    },
    {
      type: "sectionView",
      alias: "Umbfy.MediaOrder.SectionView.Collections",
      name: "Media Order Collections",
      element: () => import("../views/media-order-collections.element.js"),
      weight: 90,
      meta: {
        label: "Collections",
        pathname: "umbfy-collections",
        icon: "icon-thumbnail-list",
      },
      conditions: [mediaSectionCondition],
    },
    {
      type: "sectionView",
      alias: "Umbfy.MediaOrder.SectionView.Insights",
      name: "Media Order Insights",
      element: () => import("../views/media-order-insights.element.js"),
      weight: 80,
      meta: {
        label: "Insights",
        pathname: "umbfy-insights",
        icon: "icon-chart-curve",
      },
      conditions: [mediaSectionCondition],
    },
    smartMediaPickerManifest,
  ] as unknown as Array<UmbExtensionManifest>;

  extensionRegistry.registerMany(replacements);
};

export const onUnload: UmbEntryPointOnUnload = (_host, _extensionRegistry) => {
  // no-op
};
