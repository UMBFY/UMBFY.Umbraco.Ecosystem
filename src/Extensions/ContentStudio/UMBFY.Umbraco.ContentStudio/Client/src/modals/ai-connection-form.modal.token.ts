import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import type { ContentStudioAiProviderDto } from "../api/content-studio-ai-providers.api.js";
import { CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL_ALIAS } from "../constants.js";

export type AiConnectionWebsiteOption = {
  key: string;
  name: string;
};

/** Live Studio selection for rejecting stale async wizard mutations. */
export type AiConnectionLiveStudioScope = {
  selectedSiteRootKey?: string;
  generation: number;
};

export type AiConnectionFormModalData = {
  mode: "create" | "edit";
  providers: ContentStudioAiProviderDto[];
  connection?: AiConnectionView | null;
  /** Names in use, so that the suggested name is a free one. */
  connectionNames?: string[];
  keyRingAllowed: boolean;
  /** Authorized website roots for connection scope selection (editable; independent of Studio). */
  websites?: AiConnectionWebsiteOption[];
  /** Initial Studio website selection (not used as connection scope lock). */
  selectedSiteRootKey?: string;
  /** Initial Studio selection generation (prefer getLiveStudioScope for async guards). */
  generation?: number;
  /**
   * Live callback: current Studio selection generation + selected site.
   * Rejects stale async responses after website/context changes without blocking intentional
   * connection-scope edits inside the wizard.
   */
  getLiveStudioScope?: () => AiConnectionLiveStudioScope;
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
