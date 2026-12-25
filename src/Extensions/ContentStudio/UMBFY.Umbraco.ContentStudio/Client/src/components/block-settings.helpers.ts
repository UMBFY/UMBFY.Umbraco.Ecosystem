import type {
  BlockFieldUse,
  BlockSettingsRequest,
  ComponentIntelligenceEntry,
  ComponentPropertyIntelligence,
} from "../api/content-studio-component-intelligence.api.js";

/** The purposes a person can choose, in the order of a page. */
export const PURPOSE_TERMS: ReadonlyArray<readonly [id: string, term: string]> = [
  ["hero", "contentStudio_blockPurposeHero"],
  ["introduction", "contentStudio_blockPurposeIntroduction"],
  ["rich-content", "contentStudio_blockPurposeText"],
  ["service-grid", "contentStudio_blockPurposeCards"],
  ["faq", "contentStudio_blockPurposeFaq"],
  ["testimonials", "contentStudio_blockPurposeQuotes"],
  ["cta", "contentStudio_blockPurposeCta"],
  ["layout-container", "contentStudio_blockPurposeLayout"],
  ["generic", "contentStudio_blockPurposeOther"],
];

const USE_TERMS: Record<BlockFieldUse, string> = {
  ai: "contentStudio_blockUseAi",
  choice: "contentStudio_blockUseChoice",
  you: "contentStudio_blockUseYou",
  never: "contentStudio_blockUseNever",
};

export const useTerm = (use: BlockFieldUse): string => USE_TERMS[use];

/** What happens to the field now. Undefined when there is nothing to choose. */
export function currentUse(field: ComponentPropertyIntelligence): BlockFieldUse | undefined {
  return field.use ?? field.uses?.[0];
}

/** A note steers what AI writes, so it is of no use to a field that AI leaves alone. */
export function takesNote(field: ComponentPropertyIntelligence): boolean {
  return currentUse(field) === "ai";
}

export type BlockChange =
  | { purposeId: string | null }
  | { aiMayUse: boolean }
  | { propertyKey: string; use: BlockFieldUse }
  | { propertyKey: string; note: string };

/** Everything that is set on the block, with one change. The server drops what equals the automatic behaviour. */
export function withChange(entry: ComponentIntelligenceEntry, change: BlockChange): BlockSettingsRequest {
  const request: BlockSettingsRequest = {
    purposeId: entry.purposeSetBy === "you" || entry.purposeSetBy === "ai" ? entry.purpose.purposeId : null,
    aiMayUse: entry.aiMayUse !== false,
    fields: entry.properties
      .map((field) => ({ propertyKey: field.key, use: field.use ?? null, note: field.note ?? null }))
      .map((field) => {
        if (!("propertyKey" in change) || change.propertyKey !== field.propertyKey) return field;
        return "use" in change ? { ...field, use: change.use } : { ...field, note: change.note.trim() || null };
      })
      .filter((field) => field.use !== null || field.note !== null),
    expectedRevision: entry.settingsRevision ?? 0,
  };
  if ("purposeId" in change) request.purposeId = change.purposeId;
  if ("aiMayUse" in change) request.aiMayUse = change.aiMayUse;
  return request;
}
