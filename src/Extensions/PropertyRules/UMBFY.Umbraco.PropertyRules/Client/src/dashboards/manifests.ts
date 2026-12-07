/** The Settings dashboard. No top-level section of our own is registered. */

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "dashboard",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.Dashboard.Overview`,
    name: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX} Overview Dashboard`,
    element: () => import("./overview.element.js"),
    weight: 20,
    meta: {
      label: "#umbfyPropertyRules_name",
      pathname: "property-rules",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: "Umb.Section.Settings",
      },
    ],
  },
];
