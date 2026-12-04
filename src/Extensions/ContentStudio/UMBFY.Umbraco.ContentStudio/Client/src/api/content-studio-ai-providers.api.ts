import { CONTENT_STUDIO_AI_PROVIDERS_PATH } from "../constants.js";
import {
  contentStudioGet,
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "./content-studio-http.js";

export type { ContentStudioAuthConfig, ContentStudioRequestErrorKind as ContentStudioAiProvidersErrorKind };
export { ContentStudioRequestError, requestErrorKind as aiProvidersErrorKind };

export interface ContentStudioAiProviderDto {
  providerId: string;
  displayName: string;
  description: string;
  contractVersion: string;
  authenticationModes: string[];
  capabilities: {
    textGeneration: boolean;
    structuredOutput: boolean;
    structuredOutputMode: string;
    modelListing: boolean;
    connectionTesting: boolean;
    usageReporting: boolean;
    costEstimation: boolean;
    imageGeneration: boolean;
    visionAnalysis: boolean;
    cancellation: boolean;
  };
  configurationFields: Array<{
    fieldId: string;
    label: string;
    kind: string;
    required: boolean;
    helpText?: string | null;
    placeholder?: string | null;
  }>;
}

export interface ContentStudioAiProvidersResponse {
  providers: ContentStudioAiProviderDto[];
  rejected: Array<{ providerId?: string | null; reason: string }>;
  installHint?: string | null;
}

export async function fetchAiProviders(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioAiProvidersResponse> {
  return contentStudioGet<ContentStudioAiProvidersResponse>(
    CONTENT_STUDIO_AI_PROVIDERS_PATH,
    getConfig,
    signal,
    fetchImpl,
  );
}
