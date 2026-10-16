import { VISUAL_EDITOR_CONTENT_ALIASES } from "../shared/preview.js";
import { UMBFY_VISUAL_EDITOR_MODAL_ALIAS } from "./visual-editor.modal.token.js";

export const visualEditorManifests: Array<UmbExtensionManifest> = [
  {
    type: "modal",
    alias: UMBFY_VISUAL_EDITOR_MODAL_ALIAS,
    name: "UMBFY Visual Block Editor",
    element: () => import("./visual-editor.modal.element.js"),
  },
  {
    type: "blockEditorCustomView",
    alias: "Umbfy.StarterKit.BlockEditorCustomView.VisualEdit",
    name: "UMBFY Visual Edit Block View",
    element: () => import("./block-visual-view.element.js"),
    forContentTypeAlias: [...VISUAL_EDITOR_CONTENT_ALIASES],
    forBlockEditor: ["block-grid"],
  },
];
