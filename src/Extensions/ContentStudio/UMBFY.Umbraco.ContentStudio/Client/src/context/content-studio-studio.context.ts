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
import {
  fetchContentStudioLanguagesResult,
  type ContentStudioLanguage,
} from "../api/content-studio-languages.js";
import { fetchAuthorizedWebsiteRoots } from "../api/content-studio-websites.api.js";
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
  /** True when website-root discovery failed (distinct from an empty install). */
  websitesFailed: boolean;
  /** True when language listing failed (distinct from no languages configured). */
  culturesFailed: boolean;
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
 * Shared Studio shell context. Client state is never a substitute for backend authorization.
 *
 * Refresh cancellation and scope cancellation are separate:
 * - refresh() aborts only its own in-flight bootstrap work
 * - createScopeSignal() aborts only when website/culture generation changes
 * Components sharing a generation must not cancel each other.
 */
export class ContentStudioStudioContext extends UmbContextBase {
  #refreshAbort?: AbortController;
  #scopes = new StudioScopeRegistry();
  #state = new UmbObjectState<StudioSnapshot>({
    loading: true,
    websitesFailed: false,
    culturesFailed: false,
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
    this.#refreshAbort?.abort();
    const abort = new AbortController();
    this.#refreshAbort = abort;
    const generationAtStart = this.#state.getValue().generation;

    this.#state.update({ loading: true, errorKind: undefined });

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth || abort.signal.aborted) {
        if (!abort.signal.aborted && this.#state.getValue().generation === generationAtStart) {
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

      const [rootsResult, profilesResult, capabilities, connections, languagesResult] =
        await Promise.all([
          fetchAuthorizedWebsiteRoots(getConfig, abort.signal),
          fetchBusinessProfiles(getConfig, abort.signal)
            .then((rows) => ({ failed: false as const, rows }))
            .catch(() => ({ failed: true as const, rows: [] as BusinessProfileView[] })),
          fetchBusinessProfileCapabilities(getConfig, abort.signal).catch(() => emptyCapabilities()),
          fetchAiConnections(getConfig, abort.signal).catch(() => [] as AiConnectionView[]),
          fetchContentStudioLanguagesResult(getConfig, abort.signal),
        ]);

      if (abort.signal.aborted || this.#state.getValue().generation !== generationAtStart) return;

      const profiles = profilesResult.rows;
      const websites = this.#mergeWebsitesWithProfiles(rootsResult.websites, profiles);
      const languages = languagesResult.languages;

      const preferredSite = readStored(CONTENT_STUDIO_STORAGE_SITE_KEY);
      const preferredCulture = readStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY);
      const selectedSiteRootKey = pickAuthorizedKey(websites, preferredSite);
      const selectedCulture = pickAuthorizedCulture(languages, preferredCulture);

      const selectedWebsite = websites.find((w) => w.key === selectedSiteRootKey);
      const assignedProfile = profiles.find(
        (p) =>
          p.status !== "Archived" &&
          p.assignments?.some((a) => a.siteRootKey === selectedSiteRootKey),
      );
      const enabledConnections = connections.filter((c) => c.enabled && c.providerInstalled);
      const aiReady = enabledConnections.length > 0;

      writeStored(CONTENT_STUDIO_STORAGE_SITE_KEY, selectedSiteRootKey);
      writeStored(CONTENT_STUDIO_STORAGE_CULTURE_KEY, selectedCulture);

      this.#state.update({
        loading: false,
        errorKind: undefined,
        websitesFailed: rootsResult.failed,
        culturesFailed: languagesResult.failed, // empty languages + failed=false means genuinely none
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
      if (abort.signal.aborted || this.#state.getValue().generation !== generationAtStart) return;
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
   * Create an AbortSignal for work scoped to the current website/culture generation.
   * Does not cancel sibling scoped work or an in-flight refresh.
   * Aborts when website/culture generation changes.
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
    this.#scopes.abortAll();
    const current = this.#state.getValue();
    this.#state.update({
      ...partial,
      generation: current.generation + 1,
    });
  }

  #mergeWebsitesWithProfiles(
    roots: Array<{ key: string; name: string; path?: string }>,
    profiles: BusinessProfileView[],
  ): StudioWebsiteOption[] {
    return mergeAuthorizedWebsitesWithProfiles(roots, profiles);
  }
}

/** Pure helper — authorized roots only; profiles enrich, never invent websites. */
export function mergeAuthorizedWebsitesWithProfiles(
  roots: Array<{ key: string; name: string; path?: string }>,
  profiles: BusinessProfileView[],
): StudioWebsiteOption[] {
  const assignmentBySite = new Map<string, { profileId: string; profileName: string }>();
  for (const profile of profiles) {
    if (profile.status === "Archived") continue;
    for (const assignment of profile.assignments ?? []) {
      const key = assignment.siteRootKey?.trim();
      if (!key || assignmentBySite.has(key)) continue;
      assignmentBySite.set(key, {
        profileId: profile.id,
        profileName: profile.displayName,
      });
    }
  }

  return roots.map((root) => {
    const assignment = assignmentBySite.get(root.key);
    return {
      key: root.key,
      name: root.name,
      path: root.path,
      profileId: assignment?.profileId,
      profileName: assignment?.profileName,
    };
  });
}

/** Prefer stored selection when still authorized; otherwise first authorized option. */
export function pickAuthorizedKey(
  options: Array<{ key: string }>,
  preferred?: string,
): string | undefined {
  if (preferred && options.some((o) => o.key === preferred)) return preferred;
  return options[0]?.key;
}

export function pickAuthorizedCulture(
  cultures: Array<{ isoCode: string; isDefault?: boolean }>,
  preferred?: string,
): string | undefined {
  if (preferred && cultures.some((c) => c.isoCode === preferred)) return preferred;
  return cultures.find((c) => c.isDefault)?.isoCode ?? cultures[0]?.isoCode;
}

/** Scope abort registry used by the Studio context (refresh stays independent). */
export class StudioScopeRegistry {
  #controllers = new Set<AbortController>();

  create(): AbortSignal {
    const abort = new AbortController();
    this.#controllers.add(abort);
    abort.signal.addEventListener(
      "abort",
      () => {
        this.#controllers.delete(abort);
      },
      { once: true },
    );
    return abort.signal;
  }

  abortAll(): void {
    for (const controller of this.#controllers) {
      controller.abort();
    }
    this.#controllers.clear();
  }

  get size(): number {
    return this.#controllers.size;
  }
}

export const CONTENT_STUDIO_STUDIO_CONTEXT = new UmbContextToken<ContentStudioStudioContext>(
  "Umbfy.ContentStudio.StudioContext",
);
