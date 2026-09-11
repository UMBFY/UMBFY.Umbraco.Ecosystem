import { manifests as hubManifests } from "./manifests.js";

export const manifests: Array<UmbExtensionManifest> = [...hubManifests];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
