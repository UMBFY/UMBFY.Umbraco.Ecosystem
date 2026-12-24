import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import { CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS } from "../constants.js";

export type AiModelsModalData = {
  connection: AiConnectionView;
  canListModels: boolean;
  canMakePictures: boolean;
};

export type AiModelsModalValue = {
  saved: boolean;
};

export const CONTENT_STUDIO_AI_MODELS_MODAL = new UmbModalToken<AiModelsModalData, AiModelsModalValue>(
  CONTENT_STUDIO_AI_MODELS_MODAL_ALIAS,
  {
    modal: {
      type: "sidebar",
      size: "medium",
    },
  },
);
