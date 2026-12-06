import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import type { ContentStudioAiProviderDto } from "../api/content-studio-ai-providers.api.js";
import { CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS } from "../constants.js";

export type AiConnectionWebsiteOption = {
  key: string;
  name: string;
};

export type AiConnectionFormModalData = {
  mode: "create" | "edit";
  providers: ContentStudioAiProviderDto[];
  connection?: AiConnectionView | null;
  keyRingAllowed: boolean;
  /** Authorized website roots for scope selection. */
  websites?: AiConnectionWebsiteOption[];
  /** Current Studio website selection (captured into wizard scope). */
  selectedSiteRootKey?: string;
  /** Studio selection generation for stale-scope rejection. */
  generation?: number;
  /** Allow installation-wide connections when product/authorization permits. */
  allowInstallationWide?: boolean;
};

export type AiConnectionFormModalValue = {
  saved: boolean;
  connectionId?: string;
};

export const CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL = new UmbModalToken<
  AiConnectionFormModalData,
  AiConnectionFormModalValue
>(CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "large",
  },
});
