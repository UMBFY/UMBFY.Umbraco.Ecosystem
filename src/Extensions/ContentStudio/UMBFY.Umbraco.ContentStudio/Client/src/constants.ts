export const CONTENT_STUDIO_ALIAS_PREFIX = "Umbfy.ContentStudio";

export const CONTENT_STUDIO_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard`;

export const CONTENT_STUDIO_LOCALIZATION_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Localization.En`;

export const CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.WorkspaceView.Document.Health`;

export const CONTENT_STUDIO_AI_STUDIO_WORKSPACE_VIEW_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.WorkspaceView.Document.AiStudio`;

export const CONTENT_STUDIO_DOCUMENT_WORKSPACE_ALIAS = "Umb.Workspace.Document";

export const CONTENT_SECTION_ALIAS = "Umb.Section.Content";

export const SETTINGS_SECTION_ALIAS = "Umb.Section.Settings";

export const CONTENT_STUDIO_SETTINGS_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.Settings.Mappings`;

export const CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.AiProviders`;

export const CONTENT_STUDIO_BUSINESS_INTELLIGENCE_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.BusinessIntelligence`;

const API_ROOT = "/umbraco/management/api/v1/umbfy/content-studio";

/** Management API routes (Content section policy). */
export const CONTENT_STUDIO_STATUS_PATH = `${API_ROOT}/status`;
export const CONTENT_STUDIO_OVERVIEW_PATH = `${API_ROOT}/overview`;
export const CONTENT_STUDIO_SCHEMA_PATH = `${API_ROOT}/schema`;
export const CONTENT_STUDIO_INVENTORY_PATH = `${API_ROOT}/inventory`;
export const CONTENT_STUDIO_HEALTH_PATH = `${API_ROOT}/health`;
export const CONTENT_STUDIO_HEALTH_SUMMARY_PATH = `${CONTENT_STUDIO_HEALTH_PATH}/summary`;
export const CONTENT_STUDIO_AI_PROVIDERS_PATH = `${API_ROOT}/ai/providers`;
export const CONTENT_STUDIO_AI_CONNECTIONS_PATH = `${API_ROOT}/ai/connections`;
export const CONTENT_STUDIO_AI_CONSENT_PATH = `${API_ROOT}/ai/consent`;
export const CONTENT_STUDIO_AI_JOBS_PATH = `${API_ROOT}/ai/jobs`;
export const CONTENT_STUDIO_AI_PROPOSALS_PATH = `${API_ROOT}/ai/proposals`;
export const CONTENT_STUDIO_AI_APPLY_PATH = `${API_ROOT}/ai/apply`;
export const CONTENT_STUDIO_AI_WORKSPACE_PATH = `${API_ROOT}/ai/workspace`;
export const CONTENT_STUDIO_AI_WORKSPACE_READINESS_PATH = `${CONTENT_STUDIO_AI_WORKSPACE_PATH}/readiness`;
export const CONTENT_STUDIO_AI_WORKSPACE_PLAN_PATH = `${CONTENT_STUDIO_AI_WORKSPACE_PATH}/plan`;

export const CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiConnectionForm`;
export const CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiConsent`;
export const CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.AiPreflight`;
export const CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.ProposalReview`;
export const CONTENT_STUDIO_APPLY_CONFIRM_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.ApplyConfirm`;
export const CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Modal.BusinessProfileCreate`;

/** Business & brand intelligence (ViewBusinessProfiles / Manage* policies). */
export const CONTENT_STUDIO_BUSINESS_PROFILES_PATH = `${API_ROOT}/business-profiles`;

/** Management API routes (Settings section / ManageMappings policy). */
export const CONTENT_STUDIO_MAPPINGS_PATH = `${API_ROOT}/mappings`;
export const CONTENT_STUDIO_MAPPINGS_EFFECTIVE_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/effective`;
export const CONTENT_STUDIO_MAPPINGS_SUGGESTIONS_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/suggestions`;
export const CONTENT_STUDIO_MAPPINGS_PROMOTE_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/promote`;
export const CONTENT_STUDIO_MAPPINGS_EXPORT_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/export`;
export const CONTENT_STUDIO_MAPPINGS_IMPORT_PREVIEW_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/import/preview`;
export const CONTENT_STUDIO_MAPPINGS_IMPORT_APPLY_PATH = `${CONTENT_STUDIO_MAPPINGS_PATH}/import/apply`;
export const CONTENT_STUDIO_GUIDANCE_PATH = `${API_ROOT}/guidance`;
