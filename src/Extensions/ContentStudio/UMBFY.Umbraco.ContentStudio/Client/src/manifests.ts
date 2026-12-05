import { UMB_WORKSPACE_CONDITION_ALIAS } from "@umbraco-cms/backoffice/workspace";
import {
  CONTENT_SECTION_ALIAS,
  CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS,
  CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
  CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
  CONTENT_STUDIO_AI_STUDIO_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS,
  CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS,
  CONTENT_STUDIO_DASHBOARD_ALIAS,
  CONTENT_STUDIO_DOCUMENT_WORKSPACE_ALIAS,
  CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
  CONTENT_STUDIO_LOCALIZATION_ALIAS,
  CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS,
  CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS,
  SETTINGS_SECTION_ALIAS,
} from "./constants.js";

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
    type: "dashboard",
    alias: CONTENT_STUDIO_DASHBOARD_ALIAS,
    name: "Content Studio Dashboard",
    element: () => import("./components/content-studio-dashboard.element.js"),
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
    name: "Content Studio Semantic Mappings",
    element: () => import("./components/content-studio-mappings-settings.element.js"),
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
    type: "workspaceView",
    alias: CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS,
    name: "Content Studio Health & SEO (Document)",
    element: () => import("./components/content-studio-workspace.element.js"),
    weight: 40,
    meta: {
      label: "#contentStudio_healthWorkspaceTitle",
      pathname: "content-studio-health",
      icon: "icon-checkbox",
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
    alias: CONTENT_STUDIO_AI_STUDIO_WORKSPACE_VIEW_ALIAS,
    name: "Content Studio AI Studio (Document)",
    element: () => import("./components/content-studio-ai-studio.element.js"),
    weight: 45,
    meta: {
      label: "#contentStudio_aiStudioTitle",
      pathname: "content-studio-ai-studio",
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
    type: "dashboard",
    alias: CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS,
    name: "Content Studio AI Providers",
    element: () => import("./components/content-studio-ai-providers.element.js"),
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
    name: "Content Studio Business Intelligence",
    element: () => import("./components/content-studio-business-intelligence.element.js"),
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
