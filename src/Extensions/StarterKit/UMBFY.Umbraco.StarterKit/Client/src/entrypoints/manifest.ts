export const manifests: Array<UmbExtensionManifest> = [
  {
    name: "Starter Kit Entrypoint",
    alias: "Umbfy.StarterKit.Entrypoint",
    type: "backofficeEntryPoint",
    js: () => import("./entrypoint.js"),
  },
];
