import type { AiJobModel, AiModelChoice } from "./content-studio-ai-models.api.js";
import { CONTENT_STUDIO_PAGE_CONTENT_PATH } from "../constants.js";
import { contentStudioGet, contentStudioGetBlob, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";
import type { GenerationJobEstimate, GenerationJobView } from "./content-studio-jobs.api.js";

export type PageSectionState = "written" | "no-text" | "failed";

export type PageContentGapKind = "image" | "link" | "content-reference" | "custom-editor" | "value";

export interface PageContentGap {
  kind: PageContentGapKind;
  propertyAlias: string;
  propertyName: string;
  mandatory: boolean;
}

export interface PageContentValue {
  key: string;
  name: string;
  kind: string;
  text: string;
  items: { values: PageContentValue[] }[];
}

export interface PageContentSection {
  sectionId: string;
  name: string;
  purpose: string;
  parentSectionId?: string | null;
  state: PageSectionState;
  failureMessage?: string | null;
  values: PageContentValue[];
  gaps: PageContentGap[];
}

export type PageQualityRule =
  | "page-fields-not-mapped"
  | "page-heading-missing"
  | "seo-title-missing"
  | "seo-title-length"
  | "seo-description-missing"
  | "seo-description-length"
  | "intro-missing"
  | "heading-order"
  | "long-paragraph"
  | "repeated-text"
  | "repeated-phrase"
  | "placeholder-text"
  | "unverified-fact"
  | "no-link"
  | "number-changed"
  | "name-changed";

export interface PageQualityFinding {
  rule: PageQualityRule;
  severity: "warning" | "info";
  sectionId?: string | null;
  detail: string;
}

export interface PageContentView {
  jobId: string;
  proposalId: string;
  planProposalId: string;
  proposalRevision: number;
  state: string;
  pageName: string;
  sections: PageContentSection[];
  findings: PageQualityFinding[];
  acceptedSectionIds: string[];
  createdDocumentKey?: string | null;
  incompleteFields: string[];
}

export interface PagePictureSuggestion {
  mediaKey: string;
  name: string;
  altText: string;
}

/** One place for a picture: `photo`, or `cards[0].photo` for an item in a list. */
export interface PagePictureSlot {
  sectionId: string;
  slot: string;
  name: string;
  mandatory: boolean;
  idea: string;
  size?: { width: number; height: number } | null;
  takesAltText: boolean;
  maxAltTextLength: number;
  suggestions: PagePictureSuggestion[];
}

export interface PageLinkSuggestion {
  documentKey: string;
  name: string;
}

/** One place for a link. A `page` takes only a page of this site; a `link` also takes a web address and has its own words. */
export interface PageLinkSlot {
  sectionId: string;
  slot: string;
  name: string;
  mandatory: boolean;
  kind: "link" | "page";
  text: string;
  suggestions: PageLinkSuggestion[];
}

/** A picture the AI service made, waiting for a person to approve it. */
export interface GeneratedPicture {
  id: string;
  sectionId: string;
  slot: string;
  description: string;
  canApprove: boolean;
}

export interface GeneratedPictures {
  /** The picture models to choose from, the suggested one first. Empty when there is none. */
  options: AiJobModel[];
  order: AiModelChoice[];
  pictures: GeneratedPicture[];
}

export interface PageContentPictureChoice {
  sectionId: string;
  slot: string;
  mediaKey: string;
  altText: string;
}

export interface PageContentLinkChoice {
  sectionId: string;
  slot: string;
  documentKey: string | null;
  url: string | null;
  text: string;
}

export interface PageContentRequest {
  planProposalId: string;
  expectedPlanRevision: number;
}

type Auth = () => Promise<ContentStudioAuthConfig>;

type JobModel = { providerConnectionId?: string; modelId?: string };

export function estimatePageContent(body: PageContentRequest, auth: Auth, signal?: AbortSignal) {
  return send<GenerationJobEstimate>("/estimate", body, auth, signal);
}

export function startPageContent(
  body: PageContentRequest & { idempotencyKey: string; confirmationBound: string },
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<GenerationJobView>("", body, auth, signal);
}

export function fetchPageContent(proposalId: string, auth: Auth, signal?: AbortSignal): Promise<PageContentView> {
  return contentStudioGet<PageContentView>(`${CONTENT_STUDIO_PAGE_CONTENT_PATH}/${proposalId}`, auth, signal);
}

export function fetchPagePictures(proposalId: string, auth: Auth, signal?: AbortSignal): Promise<PagePictureSlot[]> {
  return contentStudioGet<PagePictureSlot[]>(`${CONTENT_STUDIO_PAGE_CONTENT_PATH}/${proposalId}/pictures`, auth, signal);
}

export function fetchPageLinks(proposalId: string, auth: Auth, signal?: AbortSignal): Promise<PageLinkSlot[]> {
  return contentStudioGet<PageLinkSlot[]>(`${CONTENT_STUDIO_PAGE_CONTENT_PATH}/${proposalId}/links`, auth, signal);
}

const generatedPath = (proposalId: string) => `/${proposalId}/generated-pictures`;

export function fetchGeneratedPictures(proposalId: string, auth: Auth, signal?: AbortSignal): Promise<GeneratedPictures> {
  return contentStudioGet<GeneratedPictures>(`${CONTENT_STUDIO_PAGE_CONTENT_PATH}${generatedPath(proposalId)}`, auth, signal);
}

export function fetchGeneratedPictureFile(proposalId: string, id: string, auth: Auth, signal?: AbortSignal): Promise<Blob> {
  return contentStudioGetBlob(`${CONTENT_STUDIO_PAGE_CONTENT_PATH}${generatedPath(proposalId)}/${id}`, auth, signal);
}

export function generatePicture(
  proposalId: string,
  body: { sectionId: string; slot: string; description: string; idempotencyKey: string } & JobModel,
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<GenerationJobView>(generatedPath(proposalId), body, auth, signal);
}

export function approveGeneratedPicture(proposalId: string, id: string, auth: Auth, signal?: AbortSignal) {
  return send<{ mediaKey: string; description: string }>(`${generatedPath(proposalId)}/${id}/approve`, {}, auth, signal);
}

export function rewritePageSection(
  proposalId: string,
  sectionId: string,
  body: { expectedRevision: number; instruction: string; idempotencyKey: string },
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<GenerationJobView>(`/${proposalId}/sections/${encodeURIComponent(sectionId)}/rewrite`, body, auth, signal);
}

export function createPageDraft(
  proposalId: string,
  body: {
    expectedRevision: number;
    acceptedSectionIds: string[];
    pictures: PageContentPictureChoice[];
    links: PageContentLinkChoice[];
  },
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<PageContentView>(`/${proposalId}/create-draft`, body, auth, signal);
}

async function send<T>(path: string, body: object, auth: Auth, signal?: AbortSignal): Promise<T> {
  const result = await contentStudioSendJson<T>(`${CONTENT_STUDIO_PAGE_CONTENT_PATH}${path}`, "POST", auth, body, signal);
  if (!result) throw new Error("The server returned an empty response.");
  return result;
}
