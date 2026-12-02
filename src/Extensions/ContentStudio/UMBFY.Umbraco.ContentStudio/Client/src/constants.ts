export const CONTENT_STUDIO_ALIAS_PREFIX = "Umbfy.ContentStudio";

export const CONTENT_STUDIO_DASHBOARD_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Dashboard`;

export const CONTENT_STUDIO_LOCALIZATION_ALIAS = `${CONTENT_STUDIO_ALIAS_PREFIX}.Localization.En`;

export const CONTENT_SECTION_ALIAS = "Umb.Section.Content";

const API_ROOT = "/umbraco/management/api/v1/umbfy/content-studio";

/** Management API routes (Content section policy). */
export const CONTENT_STUDIO_STATUS_PATH = `${API_ROOT}/status`;
export const CONTENT_STUDIO_OVERVIEW_PATH = `${API_ROOT}/overview`;
export const CONTENT_STUDIO_SCHEMA_PATH = `${API_ROOT}/schema`;
export const CONTENT_STUDIO_INVENTORY_PATH = `${API_ROOT}/inventory`;
