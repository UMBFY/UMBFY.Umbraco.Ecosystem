import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  CONTENT_STUDIO_STORAGE_CULTURE_KEY,
  CONTENT_STUDIO_STORAGE_SITE_KEY,
} from "../constants.js";
import {
  fetchAiConnections,
  type AiConnectionView,
} from "../api/content-studio-ai-connections.api.js";
import {
  fetchBusinessProfileCapabilities,
  fetchBusinessProfiles,
  type BusinessProfileCapabilitiesView,
  type BusinessProfileView,
} from "../api/content-studio-business-profiles.api.js";
import { resolveDocumentLabels } from "../api/content-studio-entity-labels.js";
import {
  fetchContentStudioLanguages,
  type ContentStudioLanguage,
} from "../api/content-studio-languages.js";
import {
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
  requestErrorKind,
} from "../api/content-studio-http.js";

export type StudioWebsiteOption = {
  key: string;
  name: string;
  path?: string;
  profileId?: string;
  profileName?: string;
};

export type StudioSnapshot = {
  loading: boolean;
  errorKind?: ContentStudioRequestErrorKind;
  websites: StudioWebsiteOption[];
  cultures: ContentStudioLanguage[];
  selectedSiteRootKey?: string;
  selectedCulture?: string;
  selectedWebsite?: StudioWebsiteOption;
  assignedProfile?: BusinessProfileView;
  capabilities: BusinessProfileCapabilitiesView;
  aiConnections: AiConnectionView[];
  aiReady: boolean;
  generation: number;
};

const emptyCapabilities = (): BusinessProfileCapabilitiesView => ({
  canManageBusinessProfiles: false,
  canManageBrandGuidelines: false,
  canManageKnowledgeSources: false,
  canRunBusinessDiscovery: false,
  canReviewBusinessSuggestions: false,
});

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
 * Shared Studio shell context. Client state is never a substitute for backend authorization;
 * website/culture changes bump <c>generation</c> so outstanding requests can be abandoned.
 */
export class ContentStudioStudioContext extends UmbContextBase {
  #abort?: AbortController;
  #state = new UmbObjectState<StudioSnapshot>({
    loading: true,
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

  getSnapshot(): StudioSnapshot {
    return this.#state.getValue();
  }

  async refresh(): Promise<void> {
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;

    this.#state.update({ loading: true, errorKind: undefined });

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth || abort.signal.aborted) return;

      const getConfig = async (): Promise<ContentStudioAuthConfig> => {
        const config = auth.getOpenApiConfiguration();
        return {
          base: config.base,
          credentials: config.credentials,
          token: config.token,
        };
      };

      const [profiles, capabilities, connections, languages] = await Promise.all([
        fetchBusinessProfiles(getConfig, abort.signal).catch(() => [] as BusinessProfileView[]),
        fetchBusinessProfileCapabilities(getConfig, abort.signal).catch(() => emptyCapabilities()),
        fetchAiConnections(getConfig, abort.signal).catch(() => [] as AiConnectionView[]),
        fetchContentStudioLanguages(getConfig, abort.signal).catch(() => [] as ContentStudioLanguage[]),
      ]);

      if (abort.signal.aborted) return;

      const websites = await this.#buildWebsites(profiles, getConfig, abort.signal);
      if (abort.signal.aborted) return;

      const preferredSite = readStored(CONTENT_STUDIO_STORAGE_SITE_KEY);
      const preferredCulture = readStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY);
      const selectedSiteRootKey =
        (preferredSite && websites.some((w) => w.key === preferredSite) ? preferredSite : undefined) ??
        websites[0]?.key;
      const cultureCodes = languages.map((l) => l.isoCode);
      const selectedCulture =
        (preferredCulture && cultureCodes.includes(preferredCulture) ? preferredCulture : undefined) ??
        languages.find((l) => l.isDefault)?.isoCode ??
        languages[0]?.isoCode;

      const selectedWebsite = websites.find((w) => w.key === selectedSiteRootKey);
      const assignedProfile = profiles.find((p) =>
        p.assignments?.some((a) => a.siteRootKey === selectedSiteRootKey),
      );
      const enabledConnections = connections.filter((c) => c.enabled && c.providerInstalled);
      const aiReady = enabledConnections.length > 0;

      writeStored(CONTENT_STUDIO_STORAGE_SITE_KEY, selectedSiteRootKey);
      writeStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY, selectedCulture);

      this.#state.update({
        loading: false,
        errorKind: undefined,
        websites,
        cultures: languages,
        selectedSiteRootKey,
        selectedCulture,
        selectedWebsite,
        assignedProfile,
        capabilities,
        aiConnections: connections,
        aiReady,
      });
    } catch (error) {
      if (abort.signal.aborted) return;
      this.#state.update({
        loading: false,
        errorKind: requestErrorKind(error),
      });
    }
  }

  async selectWebsite(siteRootKey: string | undefined): Promise<void> {
    const current = this.#state.getValue();
    if ((current.selectedSiteRootKey ?? "") === (siteRootKey ?? "")) return;

    writeStored(CONTENT_STUDIO_STORAGE_SITE_KEY, siteRootKey);
    const selectedWebsite = current.websites.find((w) => w.key === siteRootKey);
    this.#state.update({
      selectedSiteRootKey: siteRootKey,
      selectedWebsite,
      assignedProfile: undefined,
      generation: current.generation + 1,
    });
    this.#abort?.abort();
    await this.refresh();
  }

  async selectCulture(culture: string | undefined): Promise<void> {
    const current = this.#state.getValue();
    if ((current.selectedCulture ?? "") === (culture ?? "")) return;

    writeStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY, culture);
    this.#state.update({
      selectedCulture: culture,
      generation: current.generation + 1,
    });
    this.#abort?.abort();
  }

  /** Create an AbortSignal tied to the current generation; aborts when site/culture changes. */
  createScopeSignal(): AbortSignal {
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;
    return abort.signal;
  }

  override destroy(): void {
    this.#abort?.abort();
    super.destroy();
  }

  async #buildWebsites(
    profiles: BusinessProfileView[],
    getConfig: () => Promise<ContentStudioAuthConfig>,
    signal: AbortSignal,
  ): Promise<StudioWebsiteOption[]> {
    const byKey = new Map<string, StudioWebsiteOption>();
    for (const profile of profiles) {
      if (profile.status === "Archived") continue;
      for (const assignment of profile.assignments ?? []) {
        const key = assignment.siteRootKey?.trim();
        if (!key || byKey.has(key)) continue;
        byKey.set(key, {
          key,
          // Prefer profile display name over raw GUID until document labels resolve.
          name: profile.displayName?.trim() || key.slice(0, 8),
          profileId: profile.id,
          profileName: profile.displayName,
        });
      }
    }

    const keys = [...byKey.keys()];
    if (keys.length === 0) return [];

    const labels = await resolveDocumentLabels(keys, getConfig, signal).catch(
      () => ({}) as Record<string, { name: string; path?: string }>,
    );
    return keys.map((key) => {
      const base = byKey.get(key)!;
      const label = labels[key];
      const resolvedName = label?.name?.trim();
      const looksLikeGuidStub = !resolvedName || /^[0-9a-f]{8}$/i.test(resolvedName);
      return {
        ...base,
        name: looksLikeGuidStub
          ? base.profileName?.trim() || base.name
          : resolvedName,
        path: label?.path,
      };
    });
  }
}

export const CONTENT_STUDIO_STUDIO_CONTEXT = new UmbContextToken<ContentStudioStudioContext>(
  "Umbfy.ContentStudio.StudioContext",
);
