import {
  CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH,
} from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

export interface ComponentPurposeSuggestion {
  purposeId: string;
  displayName: string;
  explanation: string;
  /** Deterministic internal score — do not display as a percentage in UI. */
  confidence: number;
  matchStrength: string;
  alternatePurposeIds: string[];
  evidence?: string[];
}

export interface ComponentGenerationReadiness {
  overall: string;
  textGeneration: string;
  mandatoryProperties: string;
  settings: string;
  references: string;
  nestedComposition: string;
  validationConstraints: string;
  placementCompatibility: string;
  blocksAutomaticComposition: boolean;
  reasons: string[];
  requiredEditorActions: string[];
}

/** Who fills a field of a block. */
export type BlockFieldUse = "ai" | "choice" | "you" | "never";

export interface ComponentPropertyIntelligence {
  key: string;
  alias: string;
  name: string;
  dataTypeKey: string;
  dataTypeUpdatedUtc?: string | null;
  propertyEditorAlias: string;
  kind: string;
  supported: boolean;
  unsupportedReason?: string | null;
  mandatory: boolean;
  variations?: string | null;
  configurationFingerprint?: string | null;
  generationClass: string;
  generationClassReason?: string | null;
  /** Who fills this field of a block. */
  filledBy?: BlockFieldUse | "default" | null;
  /** What a person can choose, with the automatic behaviour first. */
  uses?: BlockFieldUse[];
  /** What a person chose, or nothing for the automatic behaviour. */
  use?: BlockFieldUse | null;
  helpText?: string | null;
  /** What a person wants AI to know, instead of the help text. */
  note?: string | null;
  hasDefaultValueHint: boolean;
  valueResolved: boolean;
}

export interface ComponentAreaAcceptance {
  areaKey: string;
  areaAlias: string;
  parentBlockContentTypeKey: string;
  parentBlockContentTypeAlias?: string | null;
  dataTypeKey: string;
  acceptance: string;
  allowanceKind?: string | null;
}

export interface ComponentPlacementConstraint {
  dataTypeKey: string;
  dataTypeName: string;
  editorKind: string;
  configurationFingerprint?: string | null;
  allowAtRoot?: boolean | null;
  allowInAreas?: boolean | null;
  areaAliases: string[];
  acceptedAreas: ComponentAreaAcceptance[];
  gridColumns?: number | null;
  minBlocks?: number | null;
  maxBlocks?: number | null;
  columnSpan?: number | null;
  rowSpan?: number | null;
  minColumnSpan?: number | null;
  maxColumnSpan?: number | null;
  columnSpanOptions?: number[];
  rowMinSpan?: number | null;
  rowMaxSpan?: number | null;
  areaGridColumns?: number | null;
  settingsElementTypeKey?: string | null;
  readiness?: ComponentGenerationReadiness | null;
}

export interface ComponentDependencyNode {
  contentTypeKey: string;
  alias: string;
  name: string;
  relationKind: string;
  viaPropertyTypeKey?: string | null;
  viaPropertyAlias?: string | null;
  viaDataTypeKey?: string | null;
  depth: number;
  cycleDetected: boolean;
  truncated: boolean;
}

export interface ComponentIntelligenceEntry {
  key: string;
  alias: string;
  name: string;
  isElement: boolean;
  allowedAsRoot: boolean;
  variations?: string | null;
  icon?: string | null;
  properties: ComponentPropertyIntelligence[];
  purpose: ComponentPurposeSuggestion;
  purposeSetBy?: "automatic" | "you" | "ai";
  /** False when AI adds no more blocks of this type. */
  aiMayUse?: boolean;
  settingsRevision?: number;
  generationReadiness: string;
  readinessNotes: string[];
  readiness: ComponentGenerationReadiness;
  placement: ComponentPlacementConstraint[];
  dependencies: ComponentDependencyNode[];
}

export interface ComponentIntelligenceCoverage {
  documentTypeCount: number;
  elementTypeCount: number;
  blockEditorCount: number;
  readyCount: number;
  partialCount: number;
  notReadyCount: number;
}

export interface BlockEditorIntelligence {
  dataTypeKey: string;
  dataTypeName: string;
  propertyEditorAlias: string;
  kind: string;
  configurationFingerprint?: string | null;
  gridColumns?: number | null;
  minBlocks?: number | null;
  maxBlocks?: number | null;
  useInlineEditor?: boolean | null;
  useSingleBlockMode?: boolean | null;
  blocks: Array<{
    contentElementTypeKey: string;
    contentElementTypeAlias?: string | null;
    settingsElementTypeKey?: string | null;
    settingsElementTypeAlias?: string | null;
    label?: string | null;
    allowAtRoot?: boolean | null;
    allowInAreas?: boolean | null;
    columnSpanOptions?: number[];
    rowMinSpan?: number | null;
    rowMaxSpan?: number | null;
    areas?: Array<{
      key: string;
      alias: string;
      min?: number | null;
      max?: number | null;
      columnSpan?: number | null;
      rowSpan?: number | null;
      allowanceKind: string;
      allowedElementTypeKeys: string[];
      allowedElementTypeAliases: string[];
    }>;
    suggestedPurpose?: ComponentPurposeSuggestion | null;
    readiness?: ComponentGenerationReadiness | null;
  }>;
}

export interface ComponentIntelligenceCatalogue {
  schemaFingerprint: string;
  generatedUtc: string;
  cultures: string[];
  documentTypes: ComponentIntelligenceEntry[];
  elementTypes: ComponentIntelligenceEntry[];
  blockEditors: BlockEditorIntelligence[];
  coverage: ComponentIntelligenceCoverage;
  scopeBoundary?: string;
}

export interface DocumentCompositionProperty {
  documentTypeKey: string;
  documentTypeAlias: string;
  propertyTypeKey: string;
  propertyAlias: string;
  propertyName: string;
  dataTypeKey: string;
  propertyEditorAlias: string;
  kind: string;
  variations?: string | null;
  configurationFingerprint?: string | null;
  allowedBlockContentTypeKeys: string[];
}

export interface ScopedComponentIntelligenceCatalogue {
  schemaFingerprint: string;
  generatedUtc: string;
  siteRootKey: string;
  culture: string;
  parentDocumentKey?: string | null;
  targetDocumentTypeKey?: string | null;
  targetPropertyTypeKey?: string | null;
  allowedChildDocumentTypes: Array<{ key: string; alias: string; name: string }>;
  compositionProperties: DocumentCompositionProperty[];
  allowedComponents: ComponentIntelligenceEntry[];
  blockEditors: BlockEditorIntelligence[];
  coverage: ComponentIntelligenceCoverage;
}

export interface ScopedComponentIntelligenceQuery {
  siteRootKey: string;
  culture?: string;
  parentDocumentKey?: string;
  targetDocumentTypeKey?: string;
  targetPropertyTypeKey?: string;
}

function withQuery(path: string, query: Record<string, string | undefined>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === "") continue;
    params.set(key, value);
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export async function fetchComponentIntelligenceCatalogue(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ComponentIntelligenceCatalogue> {
  return contentStudioGet<ComponentIntelligenceCatalogue>(
    CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH,
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchScopedComponentIntelligence(
  query: ScopedComponentIntelligenceQuery,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ScopedComponentIntelligenceCatalogue> {
  return contentStudioGet<ScopedComponentIntelligenceCatalogue>(
    withQuery(`${CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH}/scoped`, {
      siteRootKey: query.siteRootKey,
      culture: query.culture,
      parentDocumentKey: query.parentDocumentKey,
      targetDocumentTypeKey: query.targetDocumentTypeKey,
      targetPropertyTypeKey: query.targetPropertyTypeKey,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchComponentIntelligenceEntry(
  contentTypeKey: string,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ComponentIntelligenceEntry> {
  return contentStudioGet<ComponentIntelligenceEntry>(
    `${CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH}/${contentTypeKey}`,
    getConfig,
    signal,
    fetchImpl,
  );
}

export interface BlockSettingsRequest {
  purposeId: string | null;
  aiMayUse: boolean;
  fields: Array<{ propertyKey: string; use: BlockFieldUse | null; note: string | null }>;
  expectedRevision: number;
}

/** Replaces the settings of a block type and returns how the block works now. */
export async function saveBlockSettings(
  contentTypeKey: string,
  request: BlockSettingsRequest,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ComponentIntelligenceEntry | undefined> {
  return contentStudioSendJson<ComponentIntelligenceEntry>(
    `${CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH}/${contentTypeKey}/settings`,
    "PUT",
    getConfig,
    request,
    signal,
    fetchImpl,
  );
}

export function purposeMatchLabel(matchStrength: string | undefined): string {
  switch (matchStrength) {
    case "strong-match":
      return "Strong Match";
    case "possible-match":
      return "Possible Match";
    case "ambiguous":
      return "Ambiguous";
    case "unclassified":
      return "Unclassified";
    default:
      return matchStrength || "Unclassified";
  }
}

export function readinessLabel(status: string | undefined): string {
  switch (status) {
    case "ready":
      return "Ready";
    case "partial":
      return "Partial";
    case "not-ready":
      return "Not ready";
    case "not-applicable":
      return "Not applicable";
    default:
      return status || "Unknown";
  }
}

export function acceptanceLabel(acceptance: string | undefined): string {
  switch (acceptance) {
    case "allowed":
      return "Allowed";
    case "prohibited":
      return "Prohibited";
    case "unknown":
      return "Unknown";
    default:
      return acceptance || "Unknown";
  }
}
