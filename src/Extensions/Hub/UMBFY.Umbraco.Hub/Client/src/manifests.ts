import { UMBFY_HUB_SECTION_ALIAS, UMBFY_SECTION_PATHNAME } from "./constants.js";
import { UMBFY_IN_UMBFY_SECTION_CONDITION } from "./shell/hosted-packages.js";

const sectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: UMBFY_HUB_SECTION_ALIAS,
};

/** The UMBFY mark in the backoffice header: updates, manual upgrade steps, licences and package health. */
export const UMBFY_HUB_HEADER_APP_ALIAS = "UMBFY.Hub.HeaderApp";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "headerApp",
    alias: UMBFY_HUB_HEADER_APP_ALIAS,
    name: "UMBFY Notifications",
    element: () => import("./header/hub-header-app.element.js"),
    // Left of Collaboration (850) and Umbraco's own apps: the help, the search and the user menu stay on the right.
    weight: 900,
    // Only users who may open the UMBFY section: the endpoint answers 401 to anyone else.
    conditions: [{ alias: "Umb.Condition.SectionUserPermission", match: UMBFY_HUB_SECTION_ALIAS }],
  },
  {
    type: "localization",
    alias: "UMBFY.Hub.Localization.En",
    name: "English (UMBFY Hub)",
    weight: 100,
    meta: {
      culture: "en",
    },
    js: () => import("./lang/en.js"),
  },
  {
    type: "condition",
    alias: UMBFY_IN_UMBFY_SECTION_CONDITION,
    name: "Shown In UMBFY Section Condition",
    api: () => import("./shell/shown-in-umbfy-section.condition.js"),
  },
  {
    type: "section",
    alias: UMBFY_HUB_SECTION_ALIAS,
    name: "UMBFY Section",
    weight: 50,
    element: () => import("./ui/umbfy-hub-section.element.js"),
    meta: {
      label: "#umbfyHub_sectionLabel",
      pathname: UMBFY_SECTION_PATHNAME,
    },
  },
  {
    type: "sectionView",
    alias: "UMBFY.Hub.SectionView.Overview",
    name: "UMBFY Hub Overview",
    element: () => import("./components/hub-overview.element.js"),
    weight: 100,
    meta: {
      label: "#umbfyHub_navOverview",
      pathname: "overview",
      icon: "icon-home",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.Hub.SectionView.Packages",
    name: "UMBFY Hub Packages",
    element: () => import("./components/hub-packages.element.js"),
    weight: 90,
    meta: {
      label: "#umbfyHub_navPackages",
      pathname: "packages",
      icon: "icon-box",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.Hub.SectionView.Licences",
    name: "UMBFY Hub Licences",
    element: () => import("./components/hub-licences.element.js"),
    weight: 85,
    meta: {
      label: "#umbfyHub_navLicences",
      pathname: "licences",
      icon: "icon-certificate",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.Hub.SectionView.Configuration",
    name: "UMBFY Hub Configuration",
    element: () => import("./components/hub-configuration.element.js"),
    weight: 80,
    meta: {
      label: "#umbfyHub_navConfiguration",
      pathname: "configuration",
      icon: "icon-settings",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.Hub.SectionView.Support",
    name: "UMBFY Hub Support",
    element: () => import("./components/hub-support.element.js"),
    weight: 70,
    meta: {
      label: "#umbfyHub_navSupport",
      pathname: "support",
      icon: "icon-help-alt",
    },
    conditions: [sectionCondition],
  },
];
