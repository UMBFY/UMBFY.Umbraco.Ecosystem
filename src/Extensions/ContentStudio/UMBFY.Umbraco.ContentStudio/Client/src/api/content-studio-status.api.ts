import {
  CONTENT_STUDIO_STATUS_PATH,
} from "../constants.js";
import {
  contentStudioGet,
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "./content-studio-http.js";

export type { ContentStudioAuthConfig, ContentStudioRequestErrorKind as ContentStudioStatusErrorKind };
export { ContentStudioRequestError, requestErrorKind as statusErrorKind };

export interface ContentStudioStatus {
  packageId: string;
  name: string;
  version: string;
}

export async function fetchContentStudioStatus(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioStatus> {
  return contentStudioGet<ContentStudioStatus>(CONTENT_STUDIO_STATUS_PATH, getConfig, signal, fetchImpl);
}
