import {
  CONTENT_STUDIO_INVENTORY_PATH,
  CONTENT_STUDIO_OVERVIEW_PATH,
  CONTENT_STUDIO_SCHEMA_PATH,
} from "../constants.js";
import { contentStudioGet, type ContentStudioAuthConfig } from "./content-studio-http.js";
import type { ContentHealthSummary } from "./content-studio-health.api.js";

export interface CapabilityCoverage {
  propertyCount: number;
  supportedCount: number;
  unsupportedCount: number;
  unknownCount: number;
}

export interface ContentStudioOverview {
  packageId: string;
  name: string;
  version: string;
  schemaFingerprint: string;
  documentTypeCount: number;
  elementTypeCount: number;
  blockEditorCount: number;
  inventoryTotal: number;
  inventoryTruncated: boolean;
  coverage: CapabilityCoverage;
  cultures: string[];
  /** Provisional health summary; absent on older servers or when the assessment is unavailable. */
  health?: ContentHealthSummary | null;
}

export interface PropertyCapability {
  alias: string;
  name: string;
  dataTypeKey: string;
  propertyEditorAlias: string;
  kind: string;
  supported: boolean;
  unsupportedReason?: string | null;
  mandatory: boolean;
  variations?: string | null;
}

export interface ContentTypeProfile {
  key: string;
  alias: string;
  name: string;
  isElement: boolean;
  allowedAsRoot: boolean;
  variations?: string | null;
  icon?: string | null;
  compositions: Array<{ key: string; alias: string }>;
  allowedChildAliases: string[];
  properties: PropertyCapability[];
}

export interface BlockEditorProfile {
  dataTypeKey: string;
  dataTypeName: string;
  propertyEditorAlias: string;
  kind: string;
  gridColumns?: number | null;
  minBlocks?: number | null;
  maxBlocks?: number | null;
  blocks: Array<{
    contentElementTypeKey: string;
    contentElementTypeAlias?: string | null;
    settingsElementTypeKey?: string | null;
    settingsElementTypeAlias?: string | null;
    label?: string | null;
    areas: Array<{
      key: string;
      alias: string;
      min?: number | null;
      max?: number | null;
      allowedElementTypeAliases: string[];
    }>;
  }>;
}

export interface ContentStudioSchema {
  fingerprint: string;
  generatedUtc: string;
  cultures: string[];
  documentTypes: ContentTypeProfile[];
  elementTypes: ContentTypeProfile[];
  blockEditors: BlockEditorProfile[];
  coverage: CapabilityCoverage;
}

export interface ContentInventoryItem {
  key: string;
  name: string;
  documentTypeAlias: string;
  documentTypeName?: string | null;
  parentKey?: string | null;
  siteRootKey?: string | null;
  culture?: string | null;
  availableCultures: string[];
  publicationStatus: string;
  updateDate: string;
  publishedUrl?: string | null;
  path?: string | null;
}

export interface ContentStudioInventoryPage {
  items: ContentInventoryItem[];
  total: number;
  skip: number;
  take: number;
  truncated: boolean;
  scanned: number;
}

export interface InventoryQuery {
  skip?: number;
  take?: number;
  search?: string;
  siteRootKey?: string;
  culture?: string;
  documentTypeAlias?: string;
  publicationStatus?: string;
}

function withQuery(path: string, query: Record<string, string | number | undefined>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === "") continue;
    params.set(key, String(value));
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export async function fetchContentStudioOverview(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
  siteRootKey?: string,
  assessmentScope?: "draft" | "published",
): Promise<ContentStudioOverview> {
  return contentStudioGet<ContentStudioOverview>(
    withQuery(CONTENT_STUDIO_OVERVIEW_PATH, { siteRootKey, assessmentScope }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchContentStudioSchema(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioSchema> {
  return contentStudioGet<ContentStudioSchema>(CONTENT_STUDIO_SCHEMA_PATH, getConfig, signal, fetchImpl);
}

export async function fetchContentStudioInventory(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: InventoryQuery = {},
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioInventoryPage> {
  return contentStudioGet<ContentStudioInventoryPage>(
    withQuery(CONTENT_STUDIO_INVENTORY_PATH, {
      skip: query.skip,
      take: query.take,
      search: query.search,
      siteRootKey: query.siteRootKey,
      culture: query.culture,
      documentTypeAlias: query.documentTypeAlias,
      publicationStatus: query.publicationStatus,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchContentStudioInventoryItem(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  key: string,
  culture?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentInventoryItem> {
  return contentStudioGet<ContentInventoryItem>(
    withQuery(`${CONTENT_STUDIO_INVENTORY_PATH}/${key}`, { culture }),
    getConfig,
    signal,
    fetchImpl,
  );
}
