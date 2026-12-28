import { DEPLOY_ENTITY_TYPES } from "./ui/deploy-item.js";
import { UMBFY_EM_PERMISSIONS, UMBFY_SITE_TRANSFER_SECTION_ALIAS } from "./constants.js";

const sectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: UMBFY_SITE_TRANSFER_SECTION_ALIAS,
};

const legacyRedirectElement = () => import("./components/legacy-redirect.element.js");

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: "UMBFY.SiteTransfer.Localization.En",
    name: "English (Site Transfer)",
    weight: 100,
    meta: {
      culture: "en",
    },
    js: () => import("./lang/en.js"),
  },
  {
    type: "section",
    alias: UMBFY_SITE_TRANSFER_SECTION_ALIAS,
    name: "UMBFY Site Transfer",
    weight: 45,
    element: () => import("./ui/umbfy-em-section.element.js"),
    meta: {
      label: "#siteTransfer_sectionLabel",
      pathname: "site-transfer",
    },
  },
  // The Hub reads this and shows the Site Transfer inside the UMBFY section (docs/architecture/adr/0005). Without such a
  // Hub nothing reads it, and it keeps its own section.
  {
    type: "umbfyPackageNavigation",
    alias: "UMBFY.SiteTransfer.Navigation",
    name: "Site Transfer Navigation",
    weight: 80,
    meta: {
      label: "#siteTransfer_sectionLabel",
      section: UMBFY_SITE_TRANSFER_SECTION_ALIAS,
      items: [
        { label: "#siteTransfer_navOverview", icon: "icon-home", path: "view/overview" },
        { label: "#siteTransfer_navEnvironments", icon: "icon-globe", path: "view/environments" },
        { label: "#siteTransfer_navSyncDeploy", icon: "icon-arrivals", path: "view/sync-deploy" },
        { label: "#siteTransfer_navActivity", icon: "icon-activity", path: "view/activity" },
        { label: "#siteTransfer_navSettings", icon: "icon-settings", path: "view/settings" },
      ],
    },
  } as unknown as UmbExtensionManifest,
  // —— Primary navigation (exactly four) ——
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Overview",
    name: "Site Transfer Overview",
    element: () => import("./components/overview.element.js"),
    weight: 100,
    meta: {
      label: "#siteTransfer_navOverview",
      pathname: "overview",
      icon: "icon-home",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Environments",
    name: "Site Transfer Environments",
    element: () => import("./components/environments.element.js"),
    weight: 90,
    meta: {
      label: "#siteTransfer_navEnvironments",
      pathname: "environments",
      icon: "icon-globe",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.SyncDeploy",
    name: "Site Transfer Sync & Deploy",
    element: () => import("./components/sync-deploy.element.js"),
    weight: 80,
    meta: {
      label: "#siteTransfer_navSyncDeploy",
      pathname: "sync-deploy",
      icon: "icon-arrivals",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Activity",
    name: "Site Transfer Activity",
    element: () => import("./components/activity.element.js"),
    weight: 70,
    meta: {
      label: "#siteTransfer_navActivity",
      pathname: "activity",
      icon: "icon-activity",
    },
    conditions: [sectionCondition],
  },
  // —— Settings (gear / Help — not a primary tab) ——
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Settings",
    name: "Site Transfer Settings",
    element: () => import("./components/settings.element.js"),
    weight: 40,
    meta: {
      label: "#siteTransfer_navSettings",
      pathname: "settings",
      icon: "icon-settings",
    },
    conditions: [sectionCondition],
  },
  // —— Legacy pathnames (routable, hidden from primary tabs) ——
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Compare",
    name: "Site Transfer Compare (legacy)",
    element: legacyRedirectElement,
    weight: 20,
    meta: {
      label: "#siteTransfer_navCompare",
      pathname: "compare",
      icon: "icon-axis-rotation",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Deployments",
    name: "Site Transfer Deployments (legacy)",
    element: legacyRedirectElement,
    weight: 19,
    meta: {
      label: "#siteTransfer_navDeployments",
      pathname: "deployments",
      icon: "icon-truck",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Verification",
    name: "Site Transfer Verification (legacy)",
    element: legacyRedirectElement,
    weight: 18,
    meta: {
      label: "#siteTransfer_navVerification",
      pathname: "verification",
      icon: "icon-check",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Recovery",
    name: "Site Transfer Recovery (legacy)",
    element: legacyRedirectElement,
    weight: 17,
    meta: {
      label: "#siteTransfer_navRecovery",
      pathname: "recovery",
      icon: "icon-undo",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Setup",
    name: "Site Transfer Setup (legacy)",
    element: () => import("./components/setup.element.js"),
    weight: 16,
    meta: {
      label: "#siteTransfer_navSetup",
      pathname: "setup",
      icon: "icon-wand",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Bootstrap",
    name: "Site Transfer Bootstrap (legacy)",
    element: () => import("./components/bootstrap.element.js"),
    weight: 15,
    meta: {
      label: "#siteTransfer_navBootstrap",
      pathname: "bootstrap",
      icon: "icon-science",
    },
    conditions: [sectionCondition],
  },
  {
    type: "sectionView",
    alias: "UMBFY.SiteTransfer.SectionView.Licensing",
    name: "Site Transfer Licensing (legacy)",
    element: () => import("./components/licensing.element.js"),
    weight: 14,
    meta: {
      label: "#siteTransfer_navLicensing",
      pathname: "licensing",
      icon: "icon-lock",
    },
    conditions: [sectionCondition],
  },
  // Shown under Users > User groups, as a group of its own.
  ...UMBFY_EM_PERMISSIONS.map((verb, index) => ({
    type: "entityUserPermission",
    alias: `UMBFY.SiteTransfer.UserPermission.${verb}`,
    name: `Site Transfer ${verb} User Permission`,
    weight: 100 - index,
    forEntityTypes: ["umbfy-site-transfer"],
    meta: {
      verbs: [`UMBFY.SiteTransfer.${verb}`],
      label: `#siteTransfer_permission${verb}`,
      description: `#siteTransfer_permission${verb}Description`,
    },
  }) as UmbExtensionManifest),
  {
    type: "condition",
    alias: "UMBFY.SiteTransfer.Condition.CanDeploy",
    name: "Site Transfer Can Deploy Condition",
    api: () => import("./conditions/can-deploy.condition.js"),
  } as unknown as UmbExtensionManifest,
  // On documents, media and document types: in the tree, and under Actions in the editor.
  ...(["push", "pull"] as const).map((direction, index) => ({
    type: "entityAction",
    kind: "default",
    alias: `UMBFY.SiteTransfer.EntityAction.${direction === "push" ? "Push" : "Pull"}`,
    name: `Site Transfer ${direction} Entity Action`,
    weight: 60 - index,
    forEntityTypes: [...DEPLOY_ENTITY_TYPES],
    api: () => import("./actions/deploy.action.js"),
    meta: {
      icon: direction === "push" ? "icon-cloud-upload" : "icon-download-alt",
      label: `#siteTransfer_${direction}`,
      additionalOptions: true,
      direction,
    },
    conditions: [{ alias: "UMBFY.SiteTransfer.Condition.CanDeploy" }],
  }) as unknown as UmbExtensionManifest),
  // Modals
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.DeployItem",
    name: "Site Transfer Deploy Item Modal",
    element: () => import("./modals/deploy-item.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.DifferenceDetails",
    name: "Site Transfer Difference Details Modal",
    element: () => import("./modals/difference-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.ConnectEnvironment",
    name: "Site Transfer Connect Environment Modal",
    element: () => import("./modals/connect-environment.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.EnvironmentForm",
    name: "Site Transfer Environment Form Modal",
    element: () => import("./modals/environment-form.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.Settings",
    name: "Site Transfer Settings Modal",
    element: () => import("./modals/settings.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.EnvironmentDetails",
    name: "Site Transfer Environment Details Modal",
    element: () => import("./modals/environment-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.ActivityDetails",
    name: "Site Transfer Activity Details Modal",
    element: () => import("./modals/activity-details.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.SetupWizard",
    name: "Site Transfer Setup Wizard Modal",
    element: () => import("./modals/setup-wizard.modal.element.js"),
  },
  {
    type: "modal",
    alias: "UMBFY.SiteTransfer.Modal.LicenseActivate",
    name: "Site Transfer License Activate Modal",
    element: () => import("./modals/license-activate.modal.element.js"),
  },
];
