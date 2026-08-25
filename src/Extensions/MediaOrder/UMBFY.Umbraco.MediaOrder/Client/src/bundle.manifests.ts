import { manifests as mediaOrderManifests } from "./manifests.js";

/** Bundle manifests — currently empty since registration is done via entrypoint. */
export const manifests: Array<UmbExtensionManifest> = [...mediaOrderManifests];

/** Re-export entrypoint hooks so the same JS file serves both bundle and entrypoint. */
export { onInit, onUnload } from "./entrypoints/entrypoint.js";
