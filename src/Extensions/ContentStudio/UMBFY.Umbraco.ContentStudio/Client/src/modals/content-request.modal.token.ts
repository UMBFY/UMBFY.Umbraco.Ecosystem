import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_REQUEST_MODAL_ALIAS } from "../constants.js";

export type ContentRequestModalData = {
  contentKey: string;
  /** The language that is open in the editor. */
  culture?: string;
};

export const CONTENT_STUDIO_REQUEST_MODAL = new UmbModalToken<ContentRequestModalData, undefined>(
  CONTENT_STUDIO_REQUEST_MODAL_ALIAS,
  { modal: { type: "sidebar", size: "small" } },
);
