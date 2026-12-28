/** Form state for registering or editing a knowledge source (manual or content node). */
export type KnowledgeFormState = {
  sourceKind: string;
  contentKey: string;
  siteRootKey: string;
  culture: string;
  displayLabel: string;
  manualText: string;
};

export const EMPTY_KNOWLEDGE_FORM: KnowledgeFormState = {
  sourceKind: "Manual",
  contentKey: "",
  siteRootKey: "",
  culture: "",
  displayLabel: "",
  manualText: "",
};

export type BiKnowledgeNotifyDetail = {
  kind: "message" | "validation" | "forbidden" | "conflict" | "failed";
  text?: string;
};