import type {
  UmbEntryPointOnInit,
  UmbEntryPointOnUnload,
} from "@umbraco-cms/backoffice/extension-api";
import {
  UMB_MEDIA_COLLECTION_ALIAS,
  UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS,
  UMB_MEDIA_TABLE_COLLECTION_VIEW_ALIAS,
} from "@umbraco-cms/backoffice/media";
import { UMB_COLLECTION_ALIAS_CONDITION } from "@umbraco-cms/backoffice/collection";

const MEDIA_PICKER_MODAL_ALIAS = "Umb.Modal.MediaPicker";

const mediaCollectionCondition = {
  alias: UMB_COLLECTION_ALIAS_CONDITION,
  match: UMB_MEDIA_COLLECTION_ALIAS,
} as const;

export const onInit: UmbEntryPointOnInit = (_host, extensionRegistry) => {
  extensionRegistry.unregisterMany([
    UMB_MEDIA_COLLECTION_ALIAS,
    UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS,
    UMB_MEDIA_TABLE_COLLECTION_VIEW_ALIAS,
    MEDIA_PICKER_MODAL_ALIAS,
  ]);

  const replacements: Array<UmbExtensionManifest> = [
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
  ];

  extensionRegistry.registerMany(replacements);
};

export const onUnload: UmbEntryPointOnUnload = (_host, _extensionRegistry) => {
  // no-op
};
