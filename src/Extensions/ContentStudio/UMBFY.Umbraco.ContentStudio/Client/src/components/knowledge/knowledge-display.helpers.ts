import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import { knowledgeSourceStatusTermKey } from "../../api/content-studio-knowledge-extraction.api.js";
import {
  entityLabelOrShort,
  type ContentStudioEntityLabel,
} from "../../api/content-studio-entity-labels.js";

export function labelDocument(
  labels: Record<string, ContentStudioEntityLabel>,
  id: string,
): string {
  return entityLabelOrShort(labels, id);
}

export function sourceDisplayLabel(
  localizeTerm: (key: string) => string,
  labels: Record<string, ContentStudioEntityLabel>,
  source: KnowledgeSourceView,
): string {
  if (source.contentAccessible === false) {
    return localizeTerm("contentStudio_biContentInaccessible");
  }
  if (source.displayLabel?.trim()) return source.displayLabel.trim();
  if (source.contentKey) return labelDocument(labels, source.contentKey);
  return source.sourceKind;
}

export function knowledgeStatusLabel(localizeTerm: (key: string) => string, status: string): string {
  return localizeTerm(`contentStudio_${knowledgeSourceStatusTermKey(status)}`);
}