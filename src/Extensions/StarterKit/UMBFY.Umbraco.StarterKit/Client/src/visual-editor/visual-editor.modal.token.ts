import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { UmbBlockDataType } from "@umbraco-cms/backoffice/block";

export type VisualEditorModalData = {
  /** Element type alias, e.g. umbfyHero. */
  contentTypeAlias: string;
  /** Friendly name for the header (e.g. Hero). */
  label: string;
  /** Block Grid content key (GUID string) for highlight/scroll. */
  blockKey?: string;
  /** Snapshot of content properties when the overlay opens. */
  content: UmbBlockDataType;
  /** Snapshot of settings properties when the overlay opens. */
  settings?: UmbBlockDataType;
  /** Absolute or site-relative URL of a page the user may preview. */
  pageUrl?: string;
  /** Authorized preview pages (from Theme Designer options). */
  pages?: Array<{ name: string; url: string }>;
};

export type VisualEditorModalValue = {
  content: UmbBlockDataType;
  settings?: UmbBlockDataType;
};

export const UMBFY_VISUAL_EDITOR_MODAL_ALIAS = "UMBFY.StarterKit.Modal.VisualEditor";

export const UMBFY_VISUAL_EDITOR_MODAL = new UmbModalToken<VisualEditorModalData, VisualEditorModalValue>(
  UMBFY_VISUAL_EDITOR_MODAL_ALIAS,
  {
    modal: {
      type: "dialog",
      size: "large",
    },
  },
);
