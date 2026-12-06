import {
  CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH,
} from "../constants.js";
import { contentStudioGet, type ContentStudioAuthConfig } from "./content-studio-http.js";

export interface ComponentPurposeSuggestion {
  purposeId: string;
  displayName: string;
  explanation: string;
  confidence: number;
  alternatePurposeIds: string[];
}

export interface ComponentPropertyIntelligence {
  key: string;
  alias: string;
  name: string;
  propertyEditorAlias: string;
  kind: string;
  supported: boolean;
  unsupportedReason?: string | null;
  mandatory: boolean;
  variations?: string | null;
  generationClass: string;
  generationClassReason?: string | null;
  hasDefaultValueHint: boolean;
}

export interface ComponentPlacementConstraint {
  dataTypeKey: string;
  dataTypeName: string;
  editorKind: string;
  allowAtRoot?: boolean | null;
  allowInAreas?: boolean | null;
  areaAliases: string[];
  gridColumns?: number | null;
  minBlocks?: number | null;
  maxBlocks?: number | null;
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
  generationReadiness: string;
  readinessNotes: string[];
  placement: ComponentPlacementConstraint[];
}

export interface ComponentIntelligenceCoverage {
  documentTypeCount: number;
  elementTypeCount: number;
  blockEditorCount: number;
  readyCount: number;
  partialCount: number;
  notReadyCount: number;
}

export interface ComponentIntelligenceCatalogue {
  schemaFingerprint: string;
  generatedUtc: string;
  cultures: string[];
  documentTypes: ComponentIntelligenceEntry[];
  elementTypes: ComponentIntelligenceEntry[];
  blockEditors: Array<{
    dataTypeKey: string;
    dataTypeName: string;
    kind: string;
    gridColumns?: number | null;
    blocks: Array<{
      contentElementTypeKey: string;
      contentElementTypeAlias?: string | null;
      label?: string | null;
      allowAtRoot?: boolean | null;
      allowInAreas?: boolean | null;
      suggestedPurpose?: ComponentPurposeSuggestion | null;
    }>;
  }>;
  coverage: ComponentIntelligenceCoverage;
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
