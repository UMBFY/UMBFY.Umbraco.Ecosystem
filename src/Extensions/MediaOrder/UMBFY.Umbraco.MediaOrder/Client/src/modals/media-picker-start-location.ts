export interface MediaPickerStartOptions {
  /** Start node configured on the property. */
  configured?: string;
  /** Folder the picker was left in earlier, if any. */
  remembered?: string;
  hasMediaRootAccess: boolean;
  /** The user's media start nodes (user and user groups combined). */
  startNodes: readonly string[];
}

/**
 * Folders to try when the picker opens, best first; when none can be used it opens at the Media root, which lists the
 * user's start nodes. A user with exactly one start node opens inside it, so they can pick and upload straight away.
 * A remembered folder may come from another user of this browser, so a restricted user's is only used after an access check.
 */
export function mediaPickerStartCandidates(options: MediaPickerStartOptions): Array<{ unique: string; checkAccess: boolean }> {
  const { configured, remembered, hasMediaRootAccess, startNodes } = options;
  const candidates: Array<{ unique: string; checkAccess: boolean }> = [];
  if (remembered) candidates.push({ unique: remembered, checkAccess: !hasMediaRootAccess });
  if (configured) candidates.push({ unique: configured, checkAccess: false });
  else if (!hasMediaRootAccess && startNodes.length === 1) candidates.push({ unique: startNodes[0], checkAccess: false });
  return candidates;
}

/** True when a folder is one of the user's start nodes or lies below one. */
export function isInsideStartNodes(
  unique: string | null,
  ancestors: readonly string[],
  hasMediaRootAccess: boolean,
  startNodes: readonly string[],
): boolean {
  if (hasMediaRootAccess) return true;
  if (unique === null) return false;
  return [unique, ...ancestors].some((id) => startNodes.includes(id));
}

/** The breadcrumb never leads above the start node configured on the property (as in the native picker). */
export function trimToStartNode<T extends { unique: string | null }>(path: T[], startNodeUnique?: string): T[] {
  const index = startNodeUnique ? path.findIndex((item) => item.unique === startNodeUnique) : -1;
  return index > 0 ? path.slice(index) : path;
}

/** Marks the folders of a root-first path that lie above the user's start nodes. */
export function markNoAccess<T extends { unique: string | null }>(
  path: T[],
  hasMediaRootAccess: boolean,
  startNodes: readonly string[],
): Array<T & { noAccess: boolean }> {
  return path.map((entity, index) => ({
    ...entity,
    noAccess: !isInsideStartNodes(
      entity.unique,
      path.slice(0, index).flatMap((parent) => parent.unique ?? []),
      hasMediaRootAccess,
      startNodes,
    ),
  }));
}
