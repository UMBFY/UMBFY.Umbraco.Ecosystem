import { manifests as entrypoints } from "./entrypoints/manifest.js";
import { manifests as mediaOrderManifests } from "./manifests.js";

export const manifests: Array<UmbExtensionManifest> = [...entrypoints, ...mediaOrderManifests];
