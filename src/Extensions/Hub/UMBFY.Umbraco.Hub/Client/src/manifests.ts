import { UMBFY_HUB_SECTION_ALIAS } from "./constants.js";

const sectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: UMBFY_HUB_SECTION_ALIAS,
};

export const manifests: Array<UmbExtensionManifest> = [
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
    type: "section",
    alias: UMBFY_HUB_SECTION_ALIAS,
    name: "UMBFY Section",
    weight: 50,
    element: () => import("./ui/umbfy-hub-section.element.js"),
    meta: {
      label: "#umbfyHub_sectionLabel",
      pathname: "umbfy",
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
  {
    type: "sectionView",
    alias: "UMBFY.Hub.SectionView.About",
    name: "UMBFY Hub About",
    element: () => import("./components/hub-about.element.js"),
    weight: 60,
    meta: {
      label: "#umbfyHub_navAbout",
      pathname: "about",
      icon: "icon-info",
    },
    conditions: [sectionCondition],
  },
];
