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

export interface ContentStudioAiAccountAuthorizationOption {
  mode: string;
  displayName: string;
  operational: boolean;
  statusLabel: string;
  explanation: string;
}

export interface ContentStudioAiProviderDto {
  providerId: string;
  displayName: string;
  description: string;
  contractVersion: string;
  /** Set when the service has one address, so the setup only asks for a key. */
  fixedEndpoint?: string | null;
  /** Operational connection modes only (API key / bearer / trusted local). */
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
    oauthAuthorizationCodePkce?: boolean;
  };
  configurationFields: Array<{
    fieldId: string;
    label: string;
    kind: string;
    required: boolean;
    helpText?: string | null;
    placeholder?: string | null;
    options?: Array<{ value: string; label: string }>;
  }>;
  /** Dual-auth account options (may be informational/disabled until product policy enables them). */
  accountAuthorizationOptions?: ContentStudioAiAccountAuthorizationOption[];
}

export interface ContentStudioAiProvidersResponse {
  providers: ContentStudioAiProviderDto[];
  rejected: Array<{ providerId?: string | null; reason: string }>;
  installHint?: string | null;
  oauthFoundationEnabled?: boolean;
  advertiseOAuthInSettings?: boolean;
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
