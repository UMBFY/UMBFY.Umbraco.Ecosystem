/** The order the backoffice itself presents these types in. */
export const KIND_ORDER = [
  "Content",
  "Media",
  "DocumentType",
  "ElementType",
  "Composition",
  "DataType",
  "Template",
  "DictionaryItem",
  "Language",
  "Domain",
];

const KIND_LABELS: Record<string, string> = {
  Content: "Content",
  Media: "Media",
  DocumentType: "Document Types",
  ElementType: "Element Types",
  Composition: "Compositions",
  DataType: "Data Types",
  Template: "Templates",
  DictionaryItem: "Dictionary Items",
  Language: "Languages",
  Domain: "Domains",
};

/** A type's name as an editor knows it; an unknown kind keeps its own name rather than vanishing. */
export function kindLabel(kind: string): string {
  return KIND_LABELS[kind] ?? kind;
}
