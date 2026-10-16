import { dashboardManifests } from "./dashboards/manifests.js";
import { manifests as entrypoints } from "./entrypoints/manifest.js";
import { manifests as propertyEditors } from "./property-editors/manifests.js";
import { siteBuilderManifests } from "./property-editors/site-builder-manifests.js";
import { visualEditorManifests } from "./visual-editor/manifests.js";

export const manifests: Array<UmbExtensionManifest> = [
  ...entrypoints,
  ...propertyEditors,
  ...siteBuilderManifests,
  ...dashboardManifests,
  ...visualEditorManifests,
];

export { onInit, onUnload } from "./entrypoints/entrypoint.js";
