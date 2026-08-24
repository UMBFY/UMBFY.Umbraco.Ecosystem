import { UMB_COLLECTION_ALIAS_CONDITION } from "@umbraco-cms/backoffice/collection";

export const MEDIA_COLLECTION_ALIAS = "Umb.Collection.Media";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "collectionAction",
    alias: "Umbfy.MediaOrder.Sort",
    name: "Media Order Sort",
    meta: {
      label: "Sort by",
    },
    element: () => import("./components/media-order.element.js"),
    weight: 300,
    conditions: [
      {
        alias: UMB_COLLECTION_ALIAS_CONDITION,
        match: MEDIA_COLLECTION_ALIAS,
      },
    ],
  },
];
