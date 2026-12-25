export interface KnowledgeSourceName {
  id: string;
  name?: string | null;
  culture: string;
}

/**
 * Everything a person could leave out so far. A source that is left out is no longer in the answer of the server, but it
 * must stay in the list, or nobody could choose it again.
 */
export function rememberSources(
  known: readonly KnowledgeSourceName[],
  current: readonly KnowledgeSourceName[],
): KnowledgeSourceName[] {
  const all = new Map(known.map((s) => [s.id, s]));
  for (const source of current) all.set(source.id, source);
  return [...all.values()].sort((a, b) => (a.name ?? "\uffff").localeCompare(b.name ?? "\uffff"));
}

export function findSources(sources: readonly KnowledgeSourceName[], search: string): KnowledgeSourceName[] {
  const words = search.toLocaleLowerCase().split(/\s+/).filter(Boolean);
  return sources.filter((s) => words.every((w) => (s.name ?? "").toLocaleLowerCase().includes(w)));
}

/** The new list of sources to leave out after ticking or unticking some of them. */
export function leaveOut(excluded: readonly string[], ids: readonly string[], use: boolean): string[] {
  return use ? excluded.filter((id) => !ids.includes(id)) : [...new Set([...excluded, ...ids])];
}
