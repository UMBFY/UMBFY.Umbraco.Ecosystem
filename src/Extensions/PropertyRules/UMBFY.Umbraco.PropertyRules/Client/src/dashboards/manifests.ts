/** The Settings dashboard. No top-level section of our own is registered. */

import { UMBFY_PROPERTY_RULES_EXTENSION_PREFIX } from "../constants.js";

export const manifests: Array<UmbExtensionManifest> = [
  // The Hub reads this and shows Property Rules inside the UMBFY section (docs/architecture/adr/0005). Without such a
  // Hub nothing reads it, and the dashboard stays in Settings. It is data only: this package does not need the Hub.
  {
    type: "umbfyPackageNavigation",
    alias: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.Navigation`,
    name: "Property Rules Navigation",
    weight: 60,
    meta: {
      label: "#umbfyPropertyRules_name",
      section: "Umb.Section.Settings",
      pathname: "property-rules",
      items: [
        { label: "#umbfyPropertyRules_overviewHeadline", icon: "icon-list", path: "overview", dashboard: `${UMBFY_PROPERTY_RULES_EXTENSION_PREFIX}.Dashboard.Overview` },
      ],
    },
  } as unknown as UmbExtensionManifest,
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
