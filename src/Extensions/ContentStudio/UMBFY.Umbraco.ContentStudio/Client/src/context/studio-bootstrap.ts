import type { AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import type {
  BusinessProfileCapabilitiesView,
  BusinessProfileView,
} from "../api/content-studio-business-profiles.api.js";
import type { ContentStudioLanguage } from "../api/content-studio-languages.js";
import type { AuthorizedWebsiteRoot } from "../api/content-studio-websites.api.js";
import type { ContentStudioAuthConfig } from "../api/content-studio-http.js";
import {
  mergeAuthorizedWebsitesWithProfiles,
  pickAuthorizedCulture,
  pickAuthorizedKey,
  type StudioWebsiteOption,
} from "./studio-selection.js";

export type StudioBootstrapSources = {
  fetchAuthorizedWebsiteRoots: (
    getConfig: () => Promise<ContentStudioAuthConfig>,
    signal?: AbortSignal,
  ) => Promise<{ failed: boolean; websites: AuthorizedWebsiteRoot[] }>;
  fetchBusinessProfiles: (
    getConfig: () => Promise<ContentStudioAuthConfig>,
    signal?: AbortSignal,
  ) => Promise<BusinessProfileView[]>;
  fetchBusinessProfileCapabilities: (
    getConfig: () => Promise<ContentStudioAuthConfig>,
    signal?: AbortSignal,
  ) => Promise<BusinessProfileCapabilitiesView>;
  fetchAiConnections: (
    getConfig: () => Promise<ContentStudioAuthConfig>,
    signal?: AbortSignal,
  ) => Promise<AiConnectionView[]>;
  fetchContentStudioLanguagesResult: (
    getConfig: () => Promise<ContentStudioAuthConfig>,
    signal?: AbortSignal,
  ) => Promise<{ failed: boolean; languages: ContentStudioLanguage[] }>;
};

export type StudioBootstrapResult = {
  websitesFailed: boolean;
  culturesFailed: boolean;
  profilesFailed: boolean;
  capabilitiesFailed: boolean;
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
};

export const emptyCapabilities = (): BusinessProfileCapabilitiesView => ({
  canManageBusinessProfiles: false,
  canManageBrandGuidelines: false,
  canManageKnowledgeSources: false,
  canRunBusinessDiscovery: false,
  canReviewBusinessSuggestions: false,
});

/**
 * Loads Studio shell bootstrap data.
 * Abandons only when `signal` is aborted (a newer refresh owns the UI).
 * Culture/website selection is read at apply time so mid-flight culture changes win.
 */
export async function loadStudioBootstrap(args: {
  getConfig: () => Promise<ContentStudioAuthConfig>;
  signal: AbortSignal;
  readPreferredSite: () => string | undefined;
  readPreferredCulture: () => string | undefined;
  sources: StudioBootstrapSources;
}): Promise<StudioBootstrapResult | undefined> {
  const { getConfig, signal, sources } = args;

  let rootsResult: { failed: boolean; websites: AuthorizedWebsiteRoot[] };
  let profilesOutcome: { failed: boolean; rows: BusinessProfileView[] };
  let capabilitiesOutcome: { failed: boolean; value: BusinessProfileCapabilitiesView };
  let connectionsOutcome: { failed: boolean; rows: AiConnectionView[] };
  let languagesResult: { failed: boolean; languages: ContentStudioLanguage[] };

  try {
    [rootsResult, profilesOutcome, capabilitiesOutcome, connectionsOutcome, languagesResult] =
      await Promise.all([
        sources.fetchAuthorizedWebsiteRoots(getConfig, signal),
        sources
          .fetchBusinessProfiles(getConfig, signal)
          .then((rows) => ({ failed: false as const, rows }))
          .catch((error: unknown) => {
            if (signal.aborted) throw error;
            return { failed: true as const, rows: [] as BusinessProfileView[] };
          }),
        sources
          .fetchBusinessProfileCapabilities(getConfig, signal)
          .then((value) => ({ failed: false as const, value }))
          .catch((error: unknown) => {
            if (signal.aborted) throw error;
            return { failed: true as const, value: emptyCapabilities() };
          }),
        sources
          .fetchAiConnections(getConfig, signal)
          .then((rows) => ({ failed: false as const, rows }))
          .catch((error: unknown) => {
            if (signal.aborted) throw error;
            return { failed: true as const, rows: [] as AiConnectionView[] };
          }),
        sources.fetchContentStudioLanguagesResult(getConfig, signal),
      ]);
  } catch {
    // Only a newer refresh() abort abandons work — culture generation bumps must not.
    if (signal.aborted) return undefined;
    throw new Error("Studio bootstrap failed");
  }

  if (signal.aborted) return undefined;

  const profiles = profilesOutcome.rows;
  const websites = mergeAuthorizedWebsitesWithProfiles(rootsResult.websites, profiles);
  const languages = languagesResult.languages;

  // Re-read preferences after awaits so a mid-flight culture/site change wins.
  const preferredSite = args.readPreferredSite();
  const preferredCulture = args.readPreferredCulture();
  const selectedSiteRootKey = pickAuthorizedKey(websites, preferredSite);
  const selectedCulture = pickAuthorizedCulture(languages, preferredCulture);

  const selectedWebsite = websites.find((w) => w.key === selectedSiteRootKey);
  const assignedProfile = profilesOutcome.failed
    ? undefined
    : profiles.find(
        (p) =>
          p.status !== "Archived" &&
          p.assignments?.some((a) => a.siteRootKey === selectedSiteRootKey),
      );

  const connections = connectionsOutcome.rows;
  const enabledConnections = connections.filter((c) => c.enabled && c.providerInstalled);
  const aiReady = !connectionsOutcome.failed && enabledConnections.length > 0;

  return {
    websitesFailed: rootsResult.failed,
    culturesFailed: languagesResult.failed,
    profilesFailed: profilesOutcome.failed,
    capabilitiesFailed: capabilitiesOutcome.failed,
    aiConnectionsFailed: connectionsOutcome.failed,
    websites,
    cultures: languages,
    selectedSiteRootKey,
    selectedCulture,
    selectedWebsite,
    assignedProfile,
    capabilities: capabilitiesOutcome.value,
    aiConnections: connections,
    aiReady,
  };
}
