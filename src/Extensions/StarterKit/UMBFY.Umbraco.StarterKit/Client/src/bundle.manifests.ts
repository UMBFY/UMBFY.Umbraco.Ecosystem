import { manifests as entrypoints } from "./entrypoints/manifest.js";

export const manifests: Array<UmbExtensionManifest> = [...entrypoints];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
