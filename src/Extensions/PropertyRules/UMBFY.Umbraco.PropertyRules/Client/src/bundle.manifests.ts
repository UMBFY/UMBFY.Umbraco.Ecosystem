/**
 * The package's extension bundle. Vite builds this into
 * `wwwroot/App_Plugins/UMBFY.PropertyRules/umbfy-property-rules.js`, which
 * `umbraco-package.json` points at.
 *
 * One named export only: Umbraco's bundle loader registers every manifest array a bundle
 * module exports, so also exporting this array as the default registered each extension
 * twice and the backoffice console reported the duplicate aliases.
 */

import { manifests as dashboardManifests } from "./dashboards/manifests.js";
import { manifests as languageManifests } from "./lang/manifests.js";
import { manifests as modalManifests } from "./modals/manifests.js";
import { manifests as runtimeManifests } from "./runtime/manifests.js";
import { manifests as viewManifests } from "./views/manifests.js";

export const manifests: Array<UmbExtensionManifest> = [
  ...languageManifests,
  ...runtimeManifests,
  ...modalManifests,
  ...viewManifests,
  ...dashboardManifests,
];
