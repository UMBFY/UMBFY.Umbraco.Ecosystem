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
    alias: "UMBFY.EnvironmentManager.SectionView.Setup",
    name: "Environment Manager Setup",
    element: () => import("./components/setup.element.js"),
    weight: 95,
    meta: {
      label: "#environmentManager_navSetup",
      pathname: "setup",
      icon: "icon-wand",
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
    element: () => import("./components/compare.element.js"),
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
    element: () => import("./components/deployments.element.js"),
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
    alias: "UMBFY.EnvironmentManager.SectionView.Recovery",
    name: "Environment Manager Recovery",
    element: () => import("./components/recovery.element.js"),
    weight: 65,
    meta: {
      label: "#environmentManager_navRecovery",
      pathname: "recovery",
      icon: "icon-undo",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Bootstrap",
    name: "Environment Manager Bootstrap",
    element: () => import("./components/bootstrap.element.js"),
    weight: 60,
    meta: {
      label: "#environmentManager_navBootstrap",
      pathname: "bootstrap",
      icon: "icon-science",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.History",
    name: "Environment Manager History",
    element: () => import("./components/deployments.element.js"),
    weight: 55,
    meta: {
      label: "#environmentManager_navHistory",
      pathname: "history",
      icon: "icon-time",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Licensing",
    name: "Environment Manager Licensing",
    element: () => import("./components/licensing.element.js"),
    weight: 52,
    meta: {
      label: "#environmentManager_navLicensing",
      pathname: "licensing",
      icon: "icon-lock",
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
