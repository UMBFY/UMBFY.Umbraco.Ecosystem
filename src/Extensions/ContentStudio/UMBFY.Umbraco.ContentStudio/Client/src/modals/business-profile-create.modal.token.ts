import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS } from "../constants.js";

export type BusinessProfileCreateModalData = {
  /** Name to start with, such as the name of the website. */
  displayName?: string;
};

export type BusinessProfileCreateModalValue = {
  displayName: string;
};

export const CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL = new UmbModalToken<
  BusinessProfileCreateModalData,
  BusinessProfileCreateModalValue
>(CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "small",
  },
});
