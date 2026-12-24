export const CONTENT_STUDIO_ALIAS_PREFIX = "Umbfy.ContentStudio";

/** Dedicated backoffice section (M3.10.1). Must match ContentStudioConstants.SectionAlias. */
export const CONTENT_STUDIO_SECTION_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Section`;

export const CONTENT_STUDIO_SECTION_PATH = "/umbraco/section/content-studio";
export const CONTENT_STUDIO_AI_CONNECTORS_HREF = `${CONTENT_STUDIO_SECTION_PATH}/view/ai-connectors`;

export const CONTENT_STUDIO_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard`;

export const CONTENT_STUDIO_LOCALIZATION_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Localization.En`;

export const CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.WorkspaceView.Document`;

export const CONTENT_STUDIO_REQUEST_ENTITY_ACTION_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.EntityAction.Document.Request`;

export const CONTENT_STUDIO_REQUESTS_HEADER_APP_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.HeaderApp.Requests`;

export const CONTENT_STUDIO_DOCUMENT_WORKSPACE_ALIAS = "Umb.Workspace.Document";
export const CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_VIEW_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.WorkspaceView.DocumentType`;
export const CONTENT_STUDIO_DOCUMENT_TYPE_WORKSPACE_ALIAS = "Umb.Workspace.DocumentType";

export const CONTENT_SECTION_ALIAS = "Umb.Section.Content";

export const SETTINGS_SECTION_ALIAS = "Umb.Section.Settings";

export const CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.Settings.Mappings`;

export const CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.AiProviders`;

export const CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.BusinessIntelligence`;

/** Studio section views (grouped navigation). */
export const CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Overview`;
export const CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Onboarding`;
export const CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.CreatePage`;
export const CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.AiWorkspace`;
export const CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.ContentExplorer`;
export const CONTENT_STUDIO_VIEW_COMPONENT_EXPLORER_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.ComponentExplorer`;
export const CONTENT_STUDIO_VIEW_HEALTH_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Health`;
export const CONTENT_STUDIO_VIEW_BUSINESS_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.BusinessBrand`;
export const CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Knowledge`;
export const CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Proposals`;
export const CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Activity`;
export const CONTENT_STUDIO_VIEW_AI_CONNECTORS_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.AiConnectors`;
export const CONTENT_STUDIO_VIEW_SETTINGS_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.SectionView.Settings`;

export type ContentStudioNavGroup = "write" | "website" | "manage";

export type ContentStudioNavItem = {
  alias: string;
  pathname: string;
  labelKey: string;
  icon: string;
  group: ContentStudioNavGroup;
};

/** Ordered Studio destinations. Keep in sync with manifests.ts sectionViews. */
export const CONTENT_STUDIO_NAV_ITEMS: readonly ContentStudioNavItem[] = [
  {
    alias: CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS,
    pathname: "overview",
    labelKey: "contentStudio_navOverview",
    icon: "icon-home",
    group: "write",
  },
  {
    alias: CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS,
    pathname: "create-page",
    labelKey: "contentStudio_navCreatePage",
    icon: "icon-add",
    group: "write",
  },
  {
    alias: CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
    pathname: "ai-workspace",
    labelKey: "contentStudio_navAiWorkspace",
    icon: "icon-wand",
    group: "write",
  },
  {
    alias: CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS,
    pathname: "proposals",
    labelKey: "contentStudio_navProposals",
    icon: "icon-ordered-list",
    group: "write",
  },
  {
    alias: CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
    pathname: "content-explorer",
    labelKey: "contentStudio_navContentExplorer",
    icon: "icon-document",
    group: "website",
  },
  {
    alias: CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
    pathname: "health",
    labelKey: "contentStudio_navHealth",
    icon: "icon-checkbox",
    group: "website",
  },
  {
    alias: CONTENT_STUDIO_VIEW_COMPONENT_EXPLORER_ALIAS,
    pathname: "component-explorer",
    labelKey: "contentStudio_navComponentExplorer",
    icon: "icon-science",
    group: "website",
  },
  {
    alias: CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS,
    pathname: "onboarding",
    labelKey: "contentStudio_navOnboarding",
    icon: "icon-list",
    group: "manage",
  },
  {
    alias: CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
    pathname: "business-brand",
    labelKey: "contentStudio_navBusinessBrand",
    icon: "icon-company",
    group: "manage",
  },
  {
    alias: CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
    pathname: "knowledge",
    labelKey: "contentStudio_navKnowledge",
    icon: "icon-books",
    group: "manage",
  },
  {
    alias: CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS,
    pathname: "activity",
    labelKey: "contentStudio_navActivity",
    icon: "icon-activity",
    group: "manage",
  },
  {
    alias: CONTENT_STUDIO_VIEW_AI_CONNECTORS_ALIAS,
    pathname: "ai-connectors",
    labelKey: "contentStudio_navAiConnectors",
    icon: "icon-plugin",
    group: "manage",
  },
  {
    alias: CONTENT_STUDIO_VIEW_SETTINGS_ALIAS,
    pathname: "settings",
    labelKey: "contentStudio_navSettings",
    icon: "icon-settings",
    group: "manage",
  },
] as const;

export const CONTENT_STUDIO_NAV_GROUP_LABELS: Record<ContentStudioNavGroup, string> = {
  write: "contentStudio_navGroupWrite",
  website: "contentStudio_navGroupWebsite",
  manage: "contentStudio_navGroupManage",
};

export const CONTENT_STUDIO_STORAGE_SITE_KEY = "umbfy.contentStudio.studio.siteRootKey";
export const CONTENT_STUDIO_STORAGE_CULTURE_KEY = "umbfy.contentStudio.studio.culture";

const API_ROOT = "/umbraco/management/api/v1/umbfy/content-studio";

/** Management API routes (Content section policy). */
export const CONTENT_STUDIO_STATUS_PATH = `${API_ROOT}/status`;
export const CONTENT_STUDIO_OVERVIEW_PATH = `${API_ROOT}/overview`;
export const CONTENT_STUDIO_SCHEMA_PATH = `${API_ROOT}/schema`;
export const CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH = `${API_ROOT}/component-intelligence`;
export const CONTENT_STUDIO_PAGE_PLANS_PATH = `${API_ROOT}/page-plans`;
export const CONTENT_STUDIO_PAGE_CONTENT_PATH = `${API_ROOT}/page-content`;
export const CONTENT_STUDIO_TRANSLATIONS_PATH = `${API_ROOT}/translations`;
export const CONTENT_STUDIO_REQUESTS_PATH = `${API_ROOT}/requests`;
export const CONTENT_STUDIO_INVENTORY_PATH = `${API_ROOT}/inventory`;
export const CONTENT_STUDIO_HEALTH_PATH = `${API_ROOT}/health`;
export const CONTENT_STUDIO_HEALTH_SUMMARY_PATH = `${CONTENT_STUDIO_HEALTH_PATH}/summary`;
export const CONTENT_STUDIO_AI_PROVIDERS_PATH = `${API_ROOT}/ai/providers`;
export const CONTENT_STUDIO_AI_CONNECTIONS_PATH = `${API_ROOT}/ai/connections`;
export const CONTENT_STUDIO_AI_MODELS_PATH = `${API_ROOT}/ai/models`;
export const CONTENT_STUDIO_AI_CONSENT_PATH = `${API_ROOT}/ai/consent`;
export const CONTENT_STUDIO_PLAN_PATH = `${API_ROOT}/plan`;
export const CONTENT_STUDIO_AI_JOBS_PATH = `${API_ROOT}/ai/jobs`;
export const CONTENT_STUDIO_AI_PROPOSALS_PATH = `${API_ROOT}/ai/proposals`;
export const CONTENT_STUDIO_AI_APPLY_PATH = `${API_ROOT}/ai/apply`;
export const CONTENT_STUDIO_AI_WORKSPACE_PATH = `${API_ROOT}/ai/workspace`;
export const CONTENT_STUDIO_AI_WORKSPACE_READINESS_PATH = `${CONTENT_STUDIO_AI_WORKSPACE_PATH}/readiness`;
export const CONTENT_STUDIO_AI_WORKSPACE_PLAN_PATH = `${CONTENT_STUDIO_AI_WORKSPACE_PATH}/plan`;
export const CONTENT_STUDIO_AI_WORKSPACE_CONTEXT_PREFLIGHT_PATH = `${CONTENT_STUDIO_AI_WORKSPACE_PATH}/context-preflight`;

export const CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiConnectionForm`;
export const CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiConsent`;
export const CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiModels`;
export const CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiPreflight`;
export const CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.ProposalReview`;
export const CONTENT_STUDIO_REQUEST_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.Request`;
export const CONTENT_STUDIO_REQUESTS_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.Requests`;
export const CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.ApplyConfirm`;
export const CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.BusinessProfileCreate`;

/** Business & brand intelligence (ViewBusinessProfiles / Manage* policies). */
export const CONTENT_STUDIO_BUSINESS_PROFILES_PATH = `${API_ROOT}/business-profiles`;

/** Management API routes (Settings section / ManageMappings policy). */
export const CONTENT_STUDIO_MAPPINGS_PATH = `${API_ROOT}/mappings`;
export const CONTENT_STUDIO_MAPPINGS_EFFECTIVE_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/effective`;
export const CONTENT_STUDIO_MAPPINGS_SUGGESTIONS_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/suggestions`;
export const CONTENT_STUDIO_MAPPINGS_PROMOTE_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/promote`;
export const CONTENT_STUDIO_MAPPINGS_PROMOTE_BULK_PATH = `${CONTENT_STUDIO_MAPPINGS_PROMOTE_PATH}/bulk`;
export const CONTENT_STUDIO_MAPPINGS_AI_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/ai`;
export const CONTENT_STUDIO_MAPPINGS_EXPORT_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/export`;
export const CONTENT_STUDIO_MAPPINGS_IMPORT_PREVIEW_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/import/preview`;
export const CONTENT_STUDIO_MAPPINGS_IMPORT_APPLY_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/import/apply`;
export const CONTENT_STUDIO_GUIDANCE_PATH = `${API_ROOT}/guidance`;
