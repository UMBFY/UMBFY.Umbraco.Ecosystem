import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_REQUESTS_MODAL_ALIAS } from "../constants.js";

export const CONTENT_STUDIO_REQUESTS_MODAL = new UmbModalToken<object, undefined>(CONTENT_STUDIO_REQUESTS_MODAL_ALIAS, {
  modal: { type: "sidebar", size: "medium" },
});
