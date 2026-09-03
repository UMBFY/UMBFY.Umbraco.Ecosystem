import { manifests as contentGuardManifests } from "./manifests.js";

export const manifests: Array<UmbExtensionManifest> = [
  ...contentGuardManifests,
];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
