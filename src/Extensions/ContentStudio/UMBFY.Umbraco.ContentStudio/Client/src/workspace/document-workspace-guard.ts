type WorkspaceWithDirty = {
  getHasUnpersistedChanges?: () => boolean;
  reload?: () => Promise<void>;
};

type ContextGetter = (token: unknown) => Promise<unknown>;

/**
 * Detect unsaved document workspace edits via Umbraco's supported workspace API.
 * Never auto-saves or discards.
 */
export async function documentWorkspaceIsDirty(getContext: ContextGetter): Promise<boolean> {
  try {
    const { UMB_DOCUMENT_WORKSPACE_CONTEXT } = await import("@umbraco-cms/backoffice/document");
    const workspace = (await getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT)) as WorkspaceWithDirty | undefined;
    return workspace?.getHasUnpersistedChanges?.() === true;
  } catch {
    return false;
  }
}

export async function reloadDocumentWorkspace(getContext: ContextGetter): Promise<void> {
  try {
    const { UMB_DOCUMENT_WORKSPACE_CONTEXT } = await import("@umbraco-cms/backoffice/document");
    const workspace = (await getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT)) as WorkspaceWithDirty | undefined;
    await workspace?.reload?.();
  } catch {
    // Workspace may be unavailable outside a document context (dashboard history).
  }
}
