import { manifests as packageManifests } from "./manifests.js";

export const manifests: Array<UmbExtensionManifest> = [...packageManifests];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
