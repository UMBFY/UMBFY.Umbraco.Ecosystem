import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import type { ContentStudioAiProviderDto } from "../api/content-studio-ai-providers.api.js";
import { CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS } from "../constants.js";

export type AiConnectionFormModalData = {
  mode: "create" | "edit";
  providers: ContentStudioAiProviderDto[];
  connection?: AiConnectionView | null;
  keyRingAllowed: boolean;
};

export type AiConnectionFormModalValue = {
  saved: boolean;
};

export const CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL = new UmbModalToken<
  AiConnectionFormModalData,
  AiConnectionFormModalValue
>(CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "medium",
  },
});
