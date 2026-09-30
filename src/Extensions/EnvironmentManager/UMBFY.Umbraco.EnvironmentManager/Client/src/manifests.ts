import { UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS } from "./constants.js";

const sectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS,
};

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: "UMBFY.EnvironmentManager.Localization.En",
    name: "English (Environment Manager)",
    weight: 100,
    meta: {
      culture: "en",
    },
    js: () => import("./lang/en.js"),
  },
  {
    type: "section",
    alias: UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS,
    name: "UMBFY Environment Manager",
    weight: 45,
    meta: {
      label: "#environmentManager_sectionLabel",
      pathname: "environment-manager",
    },
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Overview",
    name: "Environment Manager Overview",
    element: () => import("./components/overview.element.js"),
    weight: 100,
    meta: {
      label: "#environmentManager_navOverview",
      pathname: "overview",
      icon: "icon-home",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Environments",
    name: "Environment Manager Environments",
    element: () => import("./components/environments.element.js"),
    weight: 90,
    meta: {
      label: "#environmentManager_navEnvironments",
      pathname: "environments",
      icon: "icon-globe",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Compare",
    name: "Environment Manager Compare",
    element: () => import("./components/coming-soon.element.js"),
    weight: 80,
    meta: {
      label: "#environmentManager_navCompare",
      pathname: "compare",
      icon: "icon-axis-rotation",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Deployments",
    name: "Environment Manager Deployments",
    element: () => import("./components/coming-soon.element.js"),
    weight: 70,
    meta: {
      label: "#environmentManager_navDeployments",
      pathname: "deployments",
      icon: "icon-truck",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.History",
    name: "Environment Manager History",
    element: () => import("./components/coming-soon.element.js"),
    weight: 60,
    meta: {
      label: "#environmentManager_navHistory",
      pathname: "history",
      icon: "icon-time",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Settings",
    name: "Environment Manager Settings",
    element: () => import("./components/settings.element.js"),
    weight: 50,
    meta: {
      label: "#environmentManager_navSettings",
      pathname: "settings",
      icon: "icon-settings",
    },
    conditions: [sectionCondition],
  },
];
