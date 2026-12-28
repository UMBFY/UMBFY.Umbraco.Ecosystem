import type { ContentStudioAuthConfig } from "./content-studio-http.js";

export type ContentStudioLanguage = {
  isoCode: string;
  name: string;
  isDefault?: boolean;
  isMandatory?: boolean;
};

export type ContentStudioLanguagesResult = {
  failed: boolean;
  languages: ContentStudioLanguage[];
};

type GetConfig = () => Promise<ContentStudioAuthConfig>;

type LanguagePayload =
  | ContentStudioLanguage[]
  | {
      items?: Array<{
        isoCode?: string | null;
        name?: string | null;
        isDefault?: boolean;
        isMandatory?: boolean;
      }>;
    };

function mapRows(payload: LanguagePayload): ContentStudioLanguage[] {
  const rows = Array.isArray(payload) ? payload : Array.isArray(payload.items) ? payload.items : [];
  return rows
    .map((row) => ({
      isoCode: (row.isoCode ?? "").trim(),
      name: (row.name ?? row.isoCode ?? "").trim(),
      isDefault: row.isDefault,
      isMandatory: row.isMandatory,
    }))
    .filter((row) => row.isoCode.length > 0);
}

/**
 * Lists installed languages from the Management API.
 * Prefer {@link fetchContentStudioLanguagesResult} when callers must distinguish failure from empty.
 */
export async function fetchContentStudioLanguages(
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioLanguage[]> {
  const result = await fetchContentStudioLanguagesResult(getConfig, signal, fetchImpl);
  return result.languages;
}

export async function fetchContentStudioLanguagesResult(
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioLanguagesResult> {
  try {
    const config = await getConfig();
    const headers: Record<string, string> = { Accept: "application/json" };
    const token = await config.token();
    if (token) headers.Authorization = `Bearer ${token}`;

    const response = await fetchImpl(`${config.base ?? ""}/umbraco/management/api/v1/language`, {
      method: "GET",
      credentials: config.credentials ?? "include",
      headers,
      signal,
    });
    if (!response.ok) return { failed: true, languages: [] };

    const payload = (await response.json()) as LanguagePayload;
    return { failed: false, languages: mapRows(payload) };
  } catch (error) {
    if (signal?.aborted) throw error;
    return { failed: true, languages: [] };
  }
}
