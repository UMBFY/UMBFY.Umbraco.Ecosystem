export type MediaTreeNode = { unique: string; noAccess?: boolean };

/**
 * The first media item in the sidebar's order that the user may open. The tree lists folders above a start node as
 * `noAccess`; those are only followed downwards.
 */
export async function findFirstAllowedMedia(
  children: (parent: string | null) => Promise<readonly MediaTreeNode[]>,
  parent: string | null = null,
): Promise<string | undefined> {
  for (const node of await children(parent)) {
    const found = node.noAccess ? await findFirstAllowedMedia(children, node.unique) : node.unique;
    if (found) return found;
  }
  return undefined;
}
