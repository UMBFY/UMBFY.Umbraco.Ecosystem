import { UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";
import {
  CONTENT_SECTION_ALIAS,
  CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
  CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS,
  CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
  CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
  CONTENT_STUDIO_DASHBOARD_ALIAS,
  CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_ALIAS,
  CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_DOCUMENT_WORKSPACE_ALIAS,
  CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_LOCALIZATION_ALIAS,
  CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
  CONTENT_STUDIO_REQUEST_ENTITY_ACTION_ALIAS,
  CONTENT_STUDIO_REQUEST_MODAL_ALIAS,
  CONTENT_STUDIO_REQUESTS_HEADER_APP_ALIAS,
  CONTENT_STUDIO_REQUESTS_MODAL_ALIAS,
  CONTENT_STUDIO_SECTION_ALIAS,
  CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
  CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS,
  CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
  CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
  CONTENT_STUDIO_VIEW_COMPONENT_EXPLORER_ALIAS,
  CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
  CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS,
  CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
  CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
  CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS,
  CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS,
  CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS,
  CONTENT_STUDIO_VIEW_AI_CONNECTORS_ALIAS,
  CONTENT_STUDIO_VIEW_SETTINGS_ALIAS,
  SETTINGS_SECTION_ALIAS,
} from "./constants.js";

const studioSectionCondition = {
  alias: "Umb.Condition.SectionAlias",
  match: CONTENT_STUDIO_SECTION_ALIAS,
};

const viewHost = () => import("./components/studio/content-studio-view-host.element.js");
const legacyRedirect = () => import("./components/studio/content-studio-legacy-redirect.element.js");

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: CONTENT_STUDIO_LOCALIZATION_ALIAS,
    name: "English (Content Studio)",
    weight: 100,
    meta: {
      culture: "en",
    },
    js: () => import("./lang/en.js"),
  },
  {
    type: "section",
    alias: CONTENT_STUDIO_SECTION_ALIAS,
    name: "Content Studio",
    weight: 40,
    element: () => import("./ui/umbfy-content-studio-section.element.js"),
    meta: {
      label: "#contentStudio_sectionLabel",
      pathname: "content-studio",
    },
  },

  // —— Studio section views (grouped navigation) ——
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS,
    name: "Content Studio Overview",
    element: () => import("./components/studio/content-studio-studio-overview.element.js"),
    weight: 100,
    meta: {
      label: "#contentStudio_navOverview",
      pathname: "overview",
      icon: "icon-home",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS,
    name: "Content Studio Create Page",
    element: viewHost,
    weight: 95,
    meta: {
      label: "#contentStudio_navCreatePage",
      pathname: "create-page",
      icon: "icon-add",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
    name: "Content Studio AI Workspace",
    element: viewHost,
    weight: 90,
    meta: {
      label: "#contentStudio_navAiWorkspace",
      pathname: "ai-workspace",
      icon: "icon-wand",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
    name: "Content Studio Content Explorer",
    element: viewHost,
    weight: 80,
    meta: {
      label: "#contentStudio_navContentExplorer",
      pathname: "content-explorer",
      icon: "icon-document",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
    name: "Content Studio Health & SEO",
    element: viewHost,
    weight: 70,
    meta: {
      label: "#contentStudio_navHealth",
      pathname: "health",
      icon: "icon-checkbox",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
    name: "Content Studio Business & Brand",
    element: viewHost,
    weight: 60,
    meta: {
      label: "#contentStudio_navBusinessBrand",
      pathname: "business-brand",
      icon: "icon-company",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_COMPONENT_EXPLORER_ALIAS,
    name: "Content Studio Component Explorer",
    element: viewHost,
    weight: 55,
    meta: {
      label: "#contentStudio_navComponentExplorer",
      pathname: "component-explorer",
      icon: "icon-science",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
    name: "Content Studio Knowledge",
    element: viewHost,
    weight: 50,
    meta: {
      label: "#contentStudio_navKnowledge",
      pathname: "knowledge",
      icon: "icon-books",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS,
    name: "Content Studio Proposals",
    element: viewHost,
    weight: 40,
    meta: {
      label: "#contentStudio_navProposals",
      pathname: "proposals",
      icon: "icon-ordered-list",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS,
    name: "Content Studio Activity & Usage",
    element: viewHost,
    weight: 30,
    meta: {
      label: "#contentStudio_navActivity",
      pathname: "activity",
      icon: "icon-activity",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS,
    name: "Content Studio Setup",
    element: () => import("./components/studio/content-studio-onboarding.element.js"),
    weight: 25,
    meta: {
      label: "#contentStudio_navOnboarding",
      pathname: "onboarding",
      icon: "icon-list",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_AI_CONNECTORS_ALIAS,
    name: "Content Studio AI connectors",
    element: viewHost,
    weight: 22,
    meta: {
      label: "#contentStudio_navAiConnectors",
      pathname: "ai-connectors",
      icon: "icon-plugin",
    },
    conditions: [studioSectionCondition],
  },
  {
    type: "sectionView",
    alias: CONTENT_STUDIO_VIEW_SETTINGS_ALIAS,
    name: "Content Studio Settings",
    element: viewHost,
    weight: 20,
    meta: {
      label: "#contentStudio_navSettings",
      pathname: "settings",
      icon: "icon-settings",
    },
    conditions: [studioSectionCondition],
  },

  // —— Legacy Content/Settings dashboards → Studio redirects (migration bridge) ——
  {
    type: "dashboard",
    alias: CONTENT_STUDIO_DASHBOARD_ALIAS,
    name: "Content Studio Dashboard (legacy redirect)",
    element: legacyRedirect,
    weight: 5,
    meta: {
      label: "#contentStudio_dashboardLabel",
      pathname: "content-studio",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: CONTENT_SECTION_ALIAS,
      },
    ],
  },
  {
    type: "dashboard",
    alias: CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
    name: "Content Studio Content Mapping (legacy redirect)",
    element: legacyRedirect,
    weight: 10,
    meta: {
      label: "#contentStudio_mappingsDashboardLabel",
      pathname: "content-studio-mappings",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: SETTINGS_SECTION_ALIAS,
      },
    ],
  },
  {
    type: "dashboard",
    alias: CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
    name: "Content Studio AI Providers (legacy redirect)",
    element: legacyRedirect,
    weight: 20,
    meta: {
      label: "#contentStudio_aiProvidersDashboardLabel",
      pathname: "content-studio-ai",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: SETTINGS_SECTION_ALIAS,
      },
    ],
  },
  {
    type: "dashboard",
    alias: CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
    name: "Content Studio Business Intelligence (legacy redirect)",
    element: legacyRedirect,
    weight: 15,
    meta: {
      label: "#contentStudio_biDashboardLabel",
      pathname: "content-studio-business-intelligence",
    },
    conditions: [
      {
        alias: "Umb.Condition.SectionAlias",
        match: CONTENT_SECTION_ALIAS,
      },
    ],
  },

  // —— Content Studio where the page is ——
  {
    type: "workspaceView",
    alias: CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
    name: "Content Studio (Document)",
    element: () => import("./components/requests/content-studio-document.element.js"),
    weight: 45,
    meta: {
      label: "#contentStudio_sectionLabel",
      pathname: "content-studio",
      icon: "icon-wand",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: CONTENT_STUDIO_DOCUMENT_WORKSPACE_ALIAS,
      },
    ],
  },
  {
    type: "workspaceView",
    alias: CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_VIEW_ALIAS,
    name: "Content Studio (Document Type)",
    element: () => import("./components/content-studio-document-type.element.js"),
    weight: 45,
    meta: {
      label: "#contentStudio_sectionLabel",
      pathname: "content-studio",
      icon: "icon-wand",
    },
    conditions: [
      {
        alias: UMB_WORKSPACE_CONDITION_ALIAS,
        match: CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_ALIAS,
      },
    ],
  },
  {
    type: "entityAction",
    kind: "default",
    alias: CONTENT_STUDIO_REQUEST_ENTITY_ACTION_ALIAS,
    name: "Content Studio Request (Document)",
    api: () => import("./components/requests/content-request.entity-action.js"),
    forEntityTypes: ["document"],
    weight: 300,
    meta: {
      icon: "icon-wand",
      label: "#contentStudio_requestAsk",
      additionalOptions: true,
    },
    conditions: [
      { alias: "Umb.Condition.UserPermission.Document", allOf: ["Umb.Document.Update"] },
      { alias: "Umb.Condition.EntityIsNotTrashed" },
    ],
  },
  {
    type: "headerApp",
    alias: CONTENT_STUDIO_REQUESTS_HEADER_APP_ALIAS,
    name: "Content Studio Requests",
    element: () => import("./components/requests/content-studio-requests-header-app.element.js"),
    weight: 500,
  },

  // —— Modals ——
  {
    type: "modal",
    alias: CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
    name: "Content Studio AI Connection Form Modal",
    element: () => import("./modals/ai-connection-form.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
    name: "Content Studio AI Consent Modal",
    element: () => import("./modals/ai-consent.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS,
    name: "Content Studio AI Models Modal",
    element: () => import("./modals/ai-models.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
    name: "Content Studio AI Preflight Modal",
    element: () => import("./modals/ai-preflight.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
    name: "Content Studio Proposal Review Modal",
    element: () => import("./modals/proposal-review.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_REQUEST_MODAL_ALIAS,
    name: "Content Studio Request Modal",
    element: () => import("./modals/content-request.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_REQUESTS_MODAL_ALIAS,
    name: "Content Studio My Requests Modal",
    element: () => import("./modals/content-requests.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
    name: "Content Studio Apply Confirm Modal",
    element: () => import("./modals/apply-confirm.modal.element.js"),
  },
  {
    type: "modal",
    alias: CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
    name: "Content Studio Business Profile Create Modal",
    element: () => import("./modals/business-profile-create.modal.element.js"),
  },
];
