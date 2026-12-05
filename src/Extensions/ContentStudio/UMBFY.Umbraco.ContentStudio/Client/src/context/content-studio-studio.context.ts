import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  CONTENT_STUDIO_STORAGE_CULTURE_KEY,
  CONTENT_STUDIO_STORAGE_SITE_KEY,
} from "../constants.js";
import { fetchAiConnections } from "../api/content-studio-ai-connections.api.js";
import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import {
  fetchBusinessProfileCapabilities,
  fetchBusinessProfiles,
} from "../api/content-studio-business-profiles.api.js";
import type {
  BusinessProfileCapabilitiesView,
  BusinessProfileView,
} from "../api/content-studio-business-profiles.api.js";
import { fetchContentStudioLanguagesResult } from "../api/content-studio-languages.js";
import type { ContentStudioLanguage } from "../api/content-studio-languages.js";
import { fetchAuthorizedWebsiteRoots } from "../api/content-studio-websites.api.js";
import {
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
  requestErrorKind,
} from "../api/content-studio-http.js";
import {
  emptyCapabilities,
  loadStudioBootstrap,
  type StudioBootstrapSources,
} from "./studio-bootstrap.js";
import {
  mergeAuthorizedWebsitesWithProfiles,
  pickAuthorizedCulture,
  pickAuthorizedKey,
  type StudioWebsiteOption,
} from "./studio-selection.js";

export type { StudioWebsiteOption };
export {
  mergeAuthorizedWebsitesWithProfiles,
  pickAuthorizedCulture,
  pickAuthorizedKey,
};

export type StudioSnapshot = {
  loading: boolean;
  errorKind?: ContentStudioRequestErrorKind;
  /** True when website-root discovery failed (distinct from an empty install). */
  websitesFailed: boolean;
  /** True when language listing failed (distinct from no languages configured). */
  culturesFailed: boolean;
  /** True when business-profile listing failed (distinct from no profiles). */
  profilesFailed: boolean;
  /** True when capabilities could not be loaded (distinct from all-false rights). */
  capabilitiesFailed: boolean;
  /** True when AI connections could not be loaded (distinct from no connections). */
  aiConnectionsFailed: boolean;
  websites: StudioWebsiteOption[];
  cultures: ContentStudioLanguage[];
  selectedSiteRootKey?: string;
  selectedCulture?: string;
  selectedWebsite?: StudioWebsiteOption;
  assignedProfile?: BusinessProfileView;
  capabilities: BusinessProfileCapabilitiesView;
  aiConnections: AiConnectionView[];
  aiReady: boolean;
  /** Bumped on website/culture change so scoped consumers abandon stale work. */
  generation: number;
};

const defaultSources: StudioBootstrapSources = {
  fetchAuthorizedWebsiteRoots,
  fetchBusinessProfiles,
  fetchBusinessProfileCapabilities,
  fetchAiConnections,
  fetchContentStudioLanguagesResult,
};

function readStored(key: string): string | undefined {
  try {
    const value = globalThis.sessionStorage?.getItem(key)?.trim();
    return value || undefined;
  } catch {
    return undefined;
  }
}

function writeStored(key: string, value: string | undefined): void {
  try {
    if (!value) {
      globalThis.sessionStorage?.removeItem(key);
      return;
    }
    globalThis.sessionStorage?.setItem(key, value);
  } catch {
    // Ignore storage failures (private mode / SSR).
  }
}

/**
 * Shared Studio shell context. Client state is never a substitute for backend authorization.
 *
 * Refresh cancellation and scope cancellation are separate:
 * - refresh() aborts only its own in-flight bootstrap work (AbortSignal)
 * - createScopeSignal() returns the shared per-generation signal; siblings share it
 * - website/culture changes rotate the generation signal without aborting refresh
 */
export class ContentStudioStudioContext extends UmbContextBase {
  #refreshAbort?: AbortController;
  #scopes = new StudioScopeRegistry();
  #sources: StudioBootstrapSources = defaultSources;
  #state = new UmbObjectState<StudioSnapshot>({
    loading: true,
    websitesFailed: false,
    culturesFailed: false,
    profilesFailed: false,
    capabilitiesFailed: false,
    aiConnectionsFailed: false,
    websites: [],
    cultures: [],
    capabilities: emptyCapabilities(),
    aiConnections: [],
    aiReady: false,
    generation: 0,
  });

  readonly snapshot = this.#state.asObservable();

  constructor(host: UmbControllerHost) {
    super(host, CONTENT_STUDIO_STUDIO_CONTEXT);
  }

  /** Test seam — replace Management API sources without mocking Umb auth. */
  replaceDataSources(partial: Partial<StudioBootstrapSources>): void {
    this.#sources = { ...this.#sources, ...partial };
  }

  getSnapshot(): StudioSnapshot {
    return this.#state.getValue();
  }

  async refresh(): Promise<void> {
    this.#refreshAbort?.abort();
    const abort = new AbortController();
    this.#refreshAbort = abort;

    this.#state.update({ loading: true, errorKind: undefined });

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth || abort.signal.aborted) {
        if (!abort.signal.aborted) {
          this.#state.update({ loading: false, errorKind: "failed" });
        }
        return;
      }

      const getConfig = async (): Promise<ContentStudioAuthConfig> => {
        const config = auth.getOpenApiConfiguration();
        return {
          base: config.base,
          credentials: config.credentials,
          token: config.token,
        };
      };

      const result = await loadStudioBootstrap({
        getConfig,
        signal: abort.signal,
        readPreferredSite: () =>
          this.#state.getValue().selectedSiteRootKey ?? readStored(CONTENT_STUDIO_STORAGE_SITE_KEY),
        readPreferredCulture: () =>
          this.#state.getValue().selectedCulture ?? readStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY),
        sources: this.#sources,
      });

      // Newer refresh owns loading — do not clear or overwrite.
      if (abort.signal.aborted || this.#refreshAbort !== abort) return;
      if (!result) {
        this.#state.update({ loading: false, errorKind: "failed" });
        return;
      }

      writeStored(CONTENT_STUDIO_STORAGE_SITE_KEY, result.selectedSiteRootKey);
      writeStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY, result.selectedCulture);

      this.#state.update({
        loading: false,
        errorKind: undefined,
        ...result,
      });
    } catch (error) {
      if (abort.signal.aborted || this.#refreshAbort !== abort) return;
      this.#state.update({
        loading: false,
        errorKind: requestErrorKind(error),
        websitesFailed: true,
      });
    }
  }

  async selectWebsite(siteRootKey: string | undefined): Promise<void> {
    const current = this.#state.getValue();
    const normalized = siteRootKey?.trim() || undefined;
    if ((current.selectedSiteRootKey ?? "") === (normalized ?? "")) return;

    if (normalized && !current.websites.some((w) => w.key === normalized)) {
      // Never select an unauthorized / unknown website from client input.
      return;
    }

    writeStored(CONTENT_STUDIO_STORAGE_SITE_KEY, normalized);
    this.#invalidateScope({
      selectedSiteRootKey: normalized,
      selectedWebsite: current.websites.find((w) => w.key === normalized),
      assignedProfile: undefined,
    });
    await this.refresh();
  }

  async selectCulture(culture: string | undefined): Promise<void> {
    const current = this.#state.getValue();
    const normalized = culture?.trim() || undefined;
    if ((current.selectedCulture ?? "") === (normalized ?? "")) return;

    if (normalized && !current.cultures.some((c) => c.isoCode === normalized)) {
      return;
    }

    writeStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY, normalized);
    this.#invalidateScope({
      selectedCulture: normalized,
    });
  }

  /**
   * Shared AbortSignal for the current website/culture generation.
   * Siblings share one controller; it aborts only when generation rotates.
   */
  createScopeSignal(): AbortSignal {
    return this.#scopes.create();
  }

  /** Current generation — consumers compare before applying async results. */
  getGeneration(): number {
    return this.#state.getValue().generation;
  }

  override destroy(): void {
    this.#refreshAbort?.abort();
    this.#scopes.abortAll();
    super.destroy();
  }

  #invalidateScope(partial: Partial<StudioSnapshot>): void {
    this.#scopes.rotate();
    const current = this.#state.getValue();
    this.#state.update({
      ...partial,
      generation: current.generation + 1,
    });
  }
}

/**
 * One AbortController per website/culture generation.
 * create() returns the shared signal; rotate() aborts and replaces it.
 */
export class StudioScopeRegistry {
  #controller = new AbortController();

  create(): AbortSignal {
    return this.#controller.signal;
  }

  /** Abort the current generation signal and open a fresh shared controller. */
  rotate(): void {
    const previous = this.#controller;
    this.#controller = new AbortController();
    previous.abort();
  }

  abortAll(): void {
    this.#controller.abort();
  }

  get size(): number {
    return this.#controller.signal.aborted ? 0 : 1;
  }
}

export const CONTENT_STUDIO_STUDIO_CONTEXT = new UmbContextToken<ContentStudioStudioContext>(
  "Umbfy.ContentStudio.StudioContext",
);
