/**
 * The package's extension bundle. Vite builds this into
 * `wwwroot/App_Plugins/UMBFY.PropertyRules/umbfy-property-rules.js`, which
 * `umbraco-package.json` points at.
 */

import { manifests as languageManifests } from "./lang/manifests.js";
import { manifests as runtimeManifests } from "./runtime/manifests.js";

export const manifests: Array<UmbExtensionManifest> = [...languageManifests, ...runtimeManifests];

export default manifests;
