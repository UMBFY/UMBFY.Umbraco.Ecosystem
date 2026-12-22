import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbContextConsumer } from "@umbraco-cms/backoffice/context-api";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import { UMB_BLOCK_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/block";

type Workspace = NonNullable<typeof UMB_CONTENT_WORKSPACE_CONTEXT.TYPE>;

/**
 * Follows some of the open document's fields as they stand on the draft (0.105), from a field of the document
 * itself or from a field of a block being edited in it.
 *
 * A field of the document finds the document's workspace directly. A block opens in a modal that is not nested
 * under that workspace, but the block manager the modal uses lives inside the document, so the workspace is
 * looked up from the block manager's own element. Whichever answers first is used; the other is ignored.
 */
export function observeDocumentDraft(
  host: UmbLitElement,
  aliases: readonly string[],
  onValue: (alias: string, value: unknown) => void,
): void {
  let bound = false;
  const bind = async (workspace: Workspace | undefined) => {
    if (!workspace || bound) return;
    bound = true;
    for (const alias of aliases) {
      host.observe(await workspace.propertyValueByAlias(alias), (value) => onValue(alias, value), `umbfy-draft-${alias}`);
    }
  };

  host.consumeContext(UMB_CONTENT_WORKSPACE_CONTEXT, (workspace) => void bind(workspace));
  host.consumeContext(UMB_BLOCK_MANAGER_CONTEXT, (manager) => {
    const element = manager?.getHostElement();
    if (!element || bound) return;
    const consumer = new UmbContextConsumer(element, UMB_CONTENT_WORKSPACE_CONTEXT, (workspace) => {
      void bind(workspace);
      consumer.destroy();
    });
    consumer.hostConnected();
  });
}
