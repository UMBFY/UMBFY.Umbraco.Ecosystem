import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import { CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS } from "../constants.js";

export type AiConsentModalData = {
  connection: AiConnectionView;
};

export type AiConsentModalValue = {
  saved: boolean;
};

export const CONTENT_STUDIO_AI_CONSENT_MODAL = new UmbModalToken<AiConsentModalData, AiConsentModalValue>(
  CONTENT_STUDIO_AI_CONSENT_MODAL_ALIAS,
  {
    modal: {
      type: "sidebar",
      size: "medium",
    },
  },
);
