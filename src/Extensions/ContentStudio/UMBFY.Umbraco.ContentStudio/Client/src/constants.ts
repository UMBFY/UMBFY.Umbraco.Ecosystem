export const CONTENT_STUDIO_ALIAS_PREFIX = "Umbfy.ContentStudio";

export const CONTENT_STUDIO_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard`;

export const CONTENT_STUDIO_LOCALIZATION_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Localization.En`;

export const CONTENT_STUDIO_DOCUMENT_WORKSPACE_VIEW_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.WorkspaceView.Document.Health`;

export const CONTENT_STUDIO_DOCUMENT_WORKSPACE_ALIAS = "Umb.Workspace.Document";

export const CONTENT_SECTION_ALIAS = "Umb.Section.Content";

const API_ROOT = "/umbraco/management/api/v1/umbfy/content-studio";

/** Management API routes (Content section policy). */
export const CONTENT_STUDIO_STATUS_PATH = `${API_ROOT}/status`;
export const CONTENT_STUDIO_OVERVIEW_PATH = `${API_ROOT}/overview`;
export const CONTENT_STUDIO_SCHEMA_PATH = `${API_ROOT}/schema`;
export const CONTENT_STUDIO_INVENTORY_PATH = `${API_ROOT}/inventory`;
export const CONTENT_STUDIO_HEALTH_PATH = `${API_ROOT}/health`;
export const CONTENT_STUDIO_HEALTH_SUMMARY_PATH = `${CONTENT_STUDIO_HEALTH_PATH}/summary`;
export const CONTENT_STUDIO_AI_PROVIDERS_PATH = `${API_ROOT}/ai/providers`;

export const CONTENT_STUDIO_AI_PROVIDERS_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard.AiProviders`;
export const SETTINGS_SECTION_ALIAS = "Umb.Section.Settings";
