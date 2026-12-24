import type {
  TranslationSkipped,
  TranslationSkipReason,
  TranslationText,
  TranslationView,
} from "../../api/content-studio-translations.api.js";

export const TRANSLATION_SKIP_TERMS: Record<TranslationSkipReason, string> = {
  shared: "contentStudio_translationSkipShared",
  copied: "contentStudio_translationSkipCopied",
  "own-blocks": "contentStudio_translationSkipOwnBlocks",
  unreadable: "contentStudio_translationSkipUnreadable",
};

/** The texts that will be saved: translated, ticked, and not changed on the page since. */
export function acceptedTextIds(view: TranslationView, excluded: ReadonlySet<string>): string[] {
  return view.texts.filter((t) => canAccept(view, t) && !excluded.has(t.id)).map((t) => t.id);
}

export function canAccept(view: TranslationView, text: TranslationText): boolean {
  return text.translation.length > 0 && !view.changedTextIds.includes(text.id);
}

/** Texts grouped by the block they are in, in page order. */
export function groupTexts(texts: TranslationText[]): { id: string; name: string; texts: TranslationText[] }[] {
  const groups = new Map<string, { id: string; name: string; texts: TranslationText[] }>();
  for (const text of texts) {
    const group = groups.get(text.groupId);
    if (group) group.texts.push(text);
    else groups.set(text.groupId, { id: text.groupId, name: text.groupName, texts: [text] });
  }
  return [...groups.values()];
}

/** Field names per reason, without repeating the same field of many equal blocks. */
export function skippedByReason(skipped: TranslationSkipped[]): { reason: TranslationSkipReason; fields: string[] }[] {
  const reasons = new Map<TranslationSkipReason, Set<string>>();
  for (const { reason, groupName, name } of skipped) {
    const fields = reasons.get(reason) ?? new Set<string>();
    fields.add(groupName ? `${groupName}: ${name}` : name);
    reasons.set(reason, fields);
  }
  return [...reasons].map(([reason, fields]) => ({ reason, fields: [...fields] }));
}
