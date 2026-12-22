import { UMBFY_PALETTE_MODAL_ALIAS } from "./palette-modal.token.js";

export const modalManifests: Array<UmbExtensionManifest> = [
  {
    type: "modal",
    alias: UMBFY_PALETTE_MODAL_ALIAS,
    name: "UMBFY Starter Kit Palette",
    element: () => import("./palette-modal.element.js"),
  },
];
