import { CONTENT_STUDIO_BUSINESS_PROFILES_PATH } from "../constants.js";
import {
  contentStudioGet,
  contentStudioSendJson,
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "./content-studio-http.js";

export type {
  ContentStudioAuthConfig,
  ContentStudioRequestErrorKind as ContentStudioBusinessProfilesErrorKind,
};
export { ContentStudioRequestError, requestErrorKind as businessProfilesErrorKind };

export type BusinessProfileStatus = "Draft" | "Active" | "Archived" | string;

export interface NamedBusinessItem {
  name?: string | null;
  description?: string | null;
}

export interface BusinessClaimItem {
  text?: string | null;
  notes?: string | null;
}

export interface BusinessDocument {
  schemaVersion?: string;
  company?: {
    companyName?: string | null;
    legalName?: string | null;
    industry?: string | null;
    categories?: string[];
    description?: string | null;
    mission?: string | null;
    vision?: string | null;
    contact?: {
      email?: string | null;
      phone?: string | null;
      websiteUrl?: string | null;
      address?: string | null;
    };
  };
  offerings?: {
    products?: NamedBusinessItem[];
    services?: NamedBusinessItem[];
    expertise?: string[];
  };
  audiences?: {
    targetAudiences?: NamedBusinessItem[];
    industriesServed?: string[];
  };
  markets?: {
    countries?: string[];
    regions?: string[];
  };
  positioning?: {
    differentiators?: string[];
    businessObjectives?: string[];
    marketingObjectives?: string[];
  };
  claims?: {
    verifiedFacts?: BusinessClaimItem[];
    approvedClaims?: BusinessClaimItem[];
    prohibitedClaims?: BusinessClaimItem[];
  };
}

export interface BrandDocument {
  schemaVersion?: string;
  identity?: {
    brandName?: string | null;
    tagline?: string | null;
    logoMediaKeys?: string[];
  };
  visual?: {
    primaryColors?: string[];
    secondaryColors?: string[];
    typographyGuidelines?: string | null;
  };
  voice?: {
    personality?: string[];
    toneOfVoice?: string | null;
    writingStyle?: string | null;
    preferredTerminology?: string[];
    restrictedTerminology?: string[];
  };
  guidelines?: {
    contentLengthPreferences?: string | null;
    callsToAction?: string[];
    audienceWritingGuidelines?: NamedBusinessItem[];
    seoGuidelines?: string | null;
    exampleApprovedContent?: string[];
  };
}

export interface BusinessSiteAssignmentView {
  id: string;
  profileId: string;
  siteRootKey: string;
  revision: number;
  updatedUtc: string;
  updatedBy: string;
}

export interface BusinessProfileView {
  id: string;
  displayName: string;
  status: BusinessProfileStatus;
  business: BusinessDocument;
  brand: BrandDocument;
  revision: number;
  createdUtc: string;
  createdBy: string;
  updatedUtc: string;
  updatedBy: string;
  assignments: BusinessSiteAssignmentView[];
}

export interface BusinessCultureOverrideView {
  id: string;
  profileId: string;
  culture: string;
  business?: BusinessDocument | null;
  brand?: BrandDocument | null;
  effectiveBusiness: BusinessDocument;
  effectiveBrand: BrandDocument;
  revision: number;
  updatedUtc: string;
  updatedBy: string;
}

export interface KnowledgeSourceView {
  id: string;
  profileId: string;
  sourceKind: string;
  contentKey?: string | null;
  siteRootKey: string;
  culture: string;
  displayLabel?: string | null;
  manualText?: string | null;
  sourceRevision?: string | null;
  extractedUtc?: string | null;
  contentFingerprint?: string | null;
  lastError?: string | null;
  itemCount?: number;
  status: string;
  revision: number;
  updatedUtc: string;
  updatedBy: string;
  /** False when content-backed details were redacted after revalidation failed. */
  contentAccessible?: boolean;
}

export interface BusinessProfileCapabilitiesView {
  canManageBusinessProfiles: boolean;
  canManageBrandGuidelines: boolean;
  canManageKnowledgeSources: boolean;
  canRunBusinessDiscovery: boolean;
  canReviewBusinessSuggestions: boolean;
}

export interface BusinessProfileCreateRequest {
  displayName: string;
  status?: string;
  business?: BusinessDocument;
  brand?: BrandDocument;
}

export interface BusinessProfileUpdateRequest {
  displayName: string;
  status: string;
  business?: BusinessDocument;
  expectedRevision: number;
}

export interface BrandDocumentUpdateRequest {
  brand: BrandDocument;
  expectedRevision: number;
}

export interface BusinessSiteAssignmentRequest {
  siteRootKey: string;
  expectedExistingAssignmentRevision?: number | null;
}

export interface BusinessCultureOverrideWriteRequest {
  culture: string;
  business?: BusinessDocument | null;
  brand?: BrandDocument | null;
  expectedRevision?: number | null;
}

export interface KnowledgeSourceWriteRequest {
  sourceKind: string;
  contentKey?: string | null;
  siteRootKey: string;
  culture?: string | null;
  displayLabel?: string | null;
  manualText?: string | null;
  sourceRevision?: string | null;
  expectedRevision?: number | null;
}

type GetConfig = () => Promise<ContentStudioAuthConfig>;

function profilesPath(suffix = ""): string {
  return `${CONTENT_STUDIO_BUSINESS_PROFILES_PATH}${suffix}`;
}

export function emptyBusinessDocument(): BusinessDocument {
  return {
    schemaVersion: "content-studio-business-document-v1",
    company: { categories: [], contact: {} },
    offerings: { products: [], services: [], expertise: [] },
    audiences: { targetAudiences: [], industriesServed: [] },
    markets: { countries: [], regions: [] },
    positioning: { differentiators: [], businessObjectives: [], marketingObjectives: [] },
    claims: { verifiedFacts: [], approvedClaims: [], prohibitedClaims: [] },
  };
}

export function emptyBrandDocument(): BrandDocument {
  return {
    schemaVersion: "content-studio-brand-document-v1",
    identity: { logoMediaKeys: [] },
    visual: { primaryColors: [], secondaryColors: [] },
    voice: { personality: [], preferredTerminology: [], restrictedTerminology: [] },
    guidelines: { callsToAction: [], audienceWritingGuidelines: [], exampleApprovedContent: [] },
  };
}

export function fetchBusinessProfileCapabilities(
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileCapabilitiesView> {
  return contentStudioGet(profilesPath("/capabilities"), getConfig, signal, fetchImpl);
}

export function fetchBusinessProfiles(
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileView[]> {
  return contentStudioGet(profilesPath(), getConfig, signal, fetchImpl);
}

export function fetchBusinessProfile(
  id: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileView> {
  return contentStudioGet(profilesPath(`/${id}`), getConfig, signal, fetchImpl);
}

export function createBusinessProfile(
  request: BusinessProfileCreateRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileView> {
  return contentStudioSendJson(profilesPath(), "POST", getConfig, request, signal, fetchImpl) as Promise<BusinessProfileView>;
}

export function updateBusinessProfile(
  id: string,
  request: BusinessProfileUpdateRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileView> {
  return contentStudioSendJson(
    profilesPath(`/${id}`),
    "PUT",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessProfileView>;
}

export function updateBrandDocument(
  id: string,
  request: BrandDocumentUpdateRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileView> {
  return contentStudioSendJson(
    profilesPath(`/${id}/brand`),
    "PUT",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessProfileView>;
}

export function archiveBusinessProfile(
  id: string,
  expectedRevision: number,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessProfileView> {
  return contentStudioSendJson(
    profilesPath(`/${id}/archive?expectedRevision=${expectedRevision}`),
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ) as Promise<BusinessProfileView>;
}

export function assignBusinessProfileSite(
  id: string,
  request: BusinessSiteAssignmentRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessSiteAssignmentView> {
  return contentStudioSendJson(
    profilesPath(`/${id}/assignments`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessSiteAssignmentView>;
}

export function unassignBusinessProfileSite(
  assignmentId: string,
  expectedRevision: number,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<void> {
  return contentStudioSendJson(
    profilesPath(`/assignments/${assignmentId}?expectedRevision=${expectedRevision}`),
    "DELETE",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ).then(() => undefined);
}

export function fetchCultureOverrides(
  id: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessCultureOverrideView[]> {
  return contentStudioGet(profilesPath(`/${id}/cultures`), getConfig, signal, fetchImpl);
}

export function upsertCultureOverride(
  id: string,
  request: BusinessCultureOverrideWriteRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessCultureOverrideView> {
  return contentStudioSendJson(
    profilesPath(`/${id}/cultures`),
    "PUT",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessCultureOverrideView>;
}

export function deleteCultureOverride(
  overrideId: string,
  expectedRevision: number,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<void> {
  return contentStudioSendJson(
    profilesPath(`/cultures/${overrideId}?expectedRevision=${expectedRevision}`),
    "DELETE",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ).then(() => undefined);
}

export function fetchEffectiveBusiness(
  id: string,
  culture: string | undefined,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDocument> {
  const query = culture ? `?culture=${encodeURIComponent(culture)}` : "";
  return contentStudioGet(profilesPath(`/${id}/effective/business${query}`), getConfig, signal, fetchImpl);
}

export function fetchEffectiveBrand(
  id: string,
  culture: string | undefined,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BrandDocument> {
  const query = culture ? `?culture=${encodeURIComponent(culture)}` : "";
  return contentStudioGet(profilesPath(`/${id}/effective/brand${query}`), getConfig, signal, fetchImpl);
}

export function fetchKnowledgeSources(
  id: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeSourceView[]> {
  return contentStudioGet(profilesPath(`/${id}/knowledge-sources`), getConfig, signal, fetchImpl);
}

export function registerKnowledgeSource(
  id: string,
  request: KnowledgeSourceWriteRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeSourceView> {
  return contentStudioSendJson(
    profilesPath(`/${id}/knowledge-sources`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeSourceView>;
}

export function updateKnowledgeSource(
  sourceId: string,
  request: KnowledgeSourceWriteRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeSourceView> {
  return contentStudioSendJson(
    profilesPath(`/knowledge-sources/${sourceId}`),
    "PUT",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeSourceView>;
}

export function deleteKnowledgeSource(
  sourceId: string,
  expectedRevision: number,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<void> {
  return contentStudioSendJson(
    profilesPath(`/knowledge-sources/${sourceId}?expectedRevision=${expectedRevision}`),
    "DELETE",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ).then(() => undefined);
}

/** Deterministic completeness for overview indicators — not an AI readiness score. */
export function profileCompleteness(profile: BusinessProfileView): {
  filled: string[];
  missing: string[];
} {
  const filled: string[] = [];
  const missing: string[] = [];
  const mark = (label: string, ok: boolean) => (ok ? filled : missing).push(label);

  const company = profile.business?.company;
  mark("Company name", !!company?.companyName?.trim());
  mark("Description", !!company?.description?.trim());
  mark("Mission", !!company?.mission?.trim());
  mark("Contact", !!(company?.contact?.email?.trim() || company?.contact?.websiteUrl?.trim()));
  mark("Products or services", (profile.business?.offerings?.products?.length ?? 0) + (profile.business?.offerings?.services?.length ?? 0) > 0);
  mark("Audiences", (profile.business?.audiences?.targetAudiences?.length ?? 0) > 0);
  mark("Brand name", !!profile.brand?.identity?.brandName?.trim());
  mark("Logo", (profile.brand?.identity?.logoMediaKeys?.length ?? 0) > 0);
  mark("Tone of voice", !!profile.brand?.voice?.toneOfVoice?.trim());
  mark("Website assignment", (profile.assignments?.length ?? 0) > 0);

  return { filled, missing };
}
