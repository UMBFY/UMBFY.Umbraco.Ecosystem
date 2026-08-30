import { manifests as collaborationManifests } from "./manifests.js";

export const manifests: Array<UmbExtensionManifest> = [...collaborationManifests];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
