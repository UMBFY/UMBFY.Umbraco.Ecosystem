import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_MEDIA_TREE_PICKER_MODAL } from "@umbraco-cms/backoffice/media";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";

/**
 * Lets the editor choose an upload folder. The tree only lists what their media start nodes allow; folders shown just as
 * the way there, and the Media root without root access, can't be chosen. Undefined = closed; null = Media root.
 */
export async function chooseUploadFolder(
  host: UmbLitElement,
  headline: string,
  canUseRoot: boolean,
): Promise<string | null | undefined> {
  try {
    const value = await umbOpenModal(host, UMB_MEDIA_TREE_PICKER_MODAL, {
      data: {
        headline,
        confirmLabel: "Choose",
        foldersOnly: true,
        multiple: false,
        hideTreeRoot: !canUseRoot,
        pickableFilter: (item) => !(item as { noAccess?: boolean }).noAccess,
      },
    });
    return value?.selection?.[0];
  } catch {
    return undefined;
  }
}
