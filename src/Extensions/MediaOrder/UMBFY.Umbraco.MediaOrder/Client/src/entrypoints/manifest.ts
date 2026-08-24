export const manifests: Array<UmbExtensionManifest> = [
  {
    name: "Media Order Entrypoint",
    alias: "Umbfy.MediaOrder.Entrypoint",
    type: "backofficeEntryPoint",
    js: () => import("./entrypoint.js"),
  },
];
