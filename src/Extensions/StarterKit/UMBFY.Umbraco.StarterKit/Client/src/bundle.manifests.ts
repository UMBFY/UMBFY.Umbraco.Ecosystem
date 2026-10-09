import { manifests as entrypoints } from "./entrypoints/manifest.js";
import { manifests as propertyEditors } from "./property-editors/manifests.js";

export const manifests: Array<UmbExtensionManifest> = [
  ...entrypoints,
  ...propertyEditors,
];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
