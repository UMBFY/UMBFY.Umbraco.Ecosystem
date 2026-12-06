/** Localization manifests. English first, then Arabic. */

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.Localization.En`,
    name: "English (Property Rules)",
    weight: 100,
    meta: { culture: "en" },
    js: () => import("./en.js"),
  },
  {
    type: "localization",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.Localization.Ar`,
    name: "Arabic (Property Rules)",
    weight: 100,
    meta: { culture: "ar" },
    js: () => import("./ar.js"),
  },
];
