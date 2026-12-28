import { UMBFY_PALETTE_MODAL_ALIAS } from "./palette-modal.token.js";
import { UMBFY_REPLACE_VALUES_MODAL_ALIAS } from "./replace-values-modal.token.js";
import { UMBFY_STYLE_MODAL_ALIAS } from "./style-modal.token.js";

export const modalManifests: Array<UmbExtensionManifest> = [
  {
    type: "modal",
    alias: UMBFY_PALETTE_MODAL_ALIAS,
    name: "UMBFY Starter Kit Palette",
    element: () => import("./palette-modal.element.js"),
  },
  {
    type: "modal",
    alias: UMBFY_STYLE_MODAL_ALIAS,
    name: "UMBFY Starter Kit Style",
    element: () => import("./style-modal.element.js"),
  },
  {
    type: "modal",
    alias: UMBFY_REPLACE_VALUES_MODAL_ALIAS,
    name: "UMBFY Starter Kit Replace Values",
    element: () => import("./replace-values-modal.element.js"),
  },
];
