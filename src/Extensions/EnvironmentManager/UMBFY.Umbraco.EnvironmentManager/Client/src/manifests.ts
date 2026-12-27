import { DEPLOY_ENTITY_TYPES } from "./ui/deploy-item.js";
import { UMBFY_EM_PERMISSIONS, UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS } from "./constants.js";

const sectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS,
};

const legacyRedirectElement = () => import("./components/legacy-redirect.element.js");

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
    element: () => import("./ui/umbfy-em-section.element.js"),
    meta: {
      label: "#environmentManager_sectionLabel",
      pathname: "environment-manager",
    },
  },
  // The Hub reads this and shows the Environment Manager inside the UMBFY section (docs/architecture/adr/0005). Without such a
  // Hub nothing reads it, and it keeps its own section.
  {
    type: "umbfyPackageNavigation",
    alias: "UMBFY.EnvironmentManager.Navigation",
    name: "Environment Manager Navigation",
    weight: 80,
    meta: {
      label: "#environmentManager_sectionLabel",
      section: UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS,
      items: [
        { label: "#environmentManager_navOverview", icon: "icon-home", path: "view/overview" },
        { label: "#environmentManager_navEnvironments", icon: "icon-globe", path: "view/environments" },
        { label: "#environmentManager_navSyncDeploy", icon: "icon-arrivals", path: "view/sync-deploy" },
        { label: "#environmentManager_navActivity", icon: "icon-activity", path: "view/activity" },
        { label: "#environmentManager_navSettings", icon: "icon-settings", path: "view/settings" },
      ],
    },
  } as unknown as UmbExtensionManifest,
  // —— Primary navigation (exactly four) ——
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
    alias: "UMBFY.EnvironmentManager.SectionView.SyncDeploy",
    name: "Environment Manager Sync & Deploy",
    element: () => import("./components/sync-deploy.element.js"),
    weight: 80,
    meta: {
      label: "#environmentManager_navSyncDeploy",
      pathname: "sync-deploy",
      icon: "icon-arrivals",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Activity",
    name: "Environment Manager Activity",
    element: () => import("./components/activity.element.js"),
    weight: 70,
    meta: {
      label: "#environmentManager_navActivity",
      pathname: "activity",
      icon: "icon-activity",
    },
    conditions: [sectionCondition],
  },
  // —— Settings (gear / Help — not a primary tab) ——
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Settings",
    name: "Environment Manager Settings",
    element: () => import("./components/settings.element.js"),
    weight: 40,
    meta: {
      label: "#environmentManager_navSettings",
      pathname: "settings",
      icon: "icon-settings",
    },
    conditions: [sectionCondition],
  },
  // —— Legacy pathnames (routable, hidden from primary tabs) ——
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Compare",
    name: "Environment Manager Compare (legacy)",
    element: legacyRedirectElement,
    weight: 20,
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
    name: "Environment Manager Deployments (legacy)",
    element: legacyRedirectElement,
    weight: 19,
    meta: {
      label: "#environmentManager_navDeployments",
      pathname: "deployments",
      icon: "icon-truck",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Verification",
    name: "Environment Manager Verification (legacy)",
    element: legacyRedirectElement,
    weight: 18,
    meta: {
      label: "#environmentManager_navVerification",
      pathname: "verification",
      icon: "icon-check",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Recovery",
    name: "Environment Manager Recovery (legacy)",
    element: legacyRedirectElement,
    weight: 17,
    meta: {
      label: "#environmentManager_navRecovery",
      pathname: "recovery",
      icon: "icon-undo",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Setup",
    name: "Environment Manager Setup (legacy)",
    element: () => import("./components/setup.element.js"),
    weight: 16,
    meta: {
      label: "#environmentManager_navSetup",
      pathname: "setup",
      icon: "icon-wand",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Bootstrap",
    name: "Environment Manager Bootstrap (legacy)",
    element: () => import("./components/bootstrap.element.js"),
    weight: 15,
    meta: {
      label: "#environmentManager_navBootstrap",
      pathname: "bootstrap",
      icon: "icon-science",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.EnvironmentManager.SectionView.Licensing",
    name: "Environment Manager Licensing (legacy)",
    element: () => import("./components/licensing.element.js"),
    weight: 14,
    meta: {
      label: "#environmentManager_navLicensing",
      pathname: "licensing",
      icon: "icon-lock",
    },
    conditions: [sectionCondition],
  },
  // Shown under Users > User groups, as a group of its own.
  ...UMBFY_EM_PERMISSIONS.map((verb, index) => ({
    type: "entityUserPermission",
    alias: `UMBFY.EnvironmentManager.UserPermission.${verb}`,
    name: `Environment Manager ${verb} User Permission`,
    weight: 100 - index,
    forEntityTypes: ["umbfy-environment-manager"],
    meta: {
      verbs: [`UMBFY.EnvironmentManager.${verb}`],
      label: `#environmentManager_permission${verb}`,
      description: `#environmentManager_permission${verb}Description`,
    },
  }) as UmbExtensionManifest),
  {
    type: "condition",
    alias: "UMBFY.EnvironmentManager.Condition.CanDeploy",
    name: "Environment Manager Can Deploy Condition",
    api: () => import("./conditions/can-deploy.condition.js"),
  } as unknown as UmbExtensionManifest,
  // On documents, media and document types: in the tree, and under Actions in the editor.
  ...(["push", "pull"] as const).map((direction, index) => ({
    type: "entityAction",
    kind: "default",
    alias: `UMBFY.EnvironmentManager.EntityAction.${direction === "push" ? "Push" : "Pull"}`,
    name: `Environment Manager ${direction} Entity Action`,
    weight: 60 - index,
    forEntityTypes: [...DEPLOY_ENTITY_TYPES],
    api: () => import("./actions/deploy.action.js"),
    meta: {
      icon: direction === "push" ? "icon-cloud-upload" : "icon-download-alt",
      label: `#environmentManager_${direction}`,
      additionalOptions: true,
      direction,
    },
    conditions: [{ alias: "UMBFY.EnvironmentManager.Condition.CanDeploy" }],
  }) as unknown as UmbExtensionManifest),
  // Modals
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.DeployItem",
    name: "Environment Manager Deploy Item Modal",
    element: () => import("./modals/deploy-item.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.DifferenceDetails",
    name: "Environment Manager Difference Details Modal",
    element: () => import("./modals/difference-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.ConnectEnvironment",
    name: "Environment Manager Connect Environment Modal",
    element: () => import("./modals/connect-environment.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.EnvironmentForm",
    name: "Environment Manager Environment Form Modal",
    element: () => import("./modals/environment-form.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.Settings",
    name: "Environment Manager Settings Modal",
    element: () => import("./modals/settings.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.EnvironmentDetails",
    name: "Environment Manager Environment Details Modal",
    element: () => import("./modals/environment-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.ActivityDetails",
    name: "Environment Manager Activity Details Modal",
    element: () => import("./modals/activity-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.SetupWizard",
    name: "Environment Manager Setup Wizard Modal",
    element: () => import("./modals/setup-wizard.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.EnvironmentManager.Modal.LicenseActivate",
    name: "Environment Manager License Activate Modal",
    element: () => import("./modals/license-activate.modal.element.js"),
  },
];
