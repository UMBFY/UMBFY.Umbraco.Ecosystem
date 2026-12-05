import type { ContentStudioAuthConfig } from "./content-studio-http.js";

export type ContentStudioLanguage = {
  isoCode: string;
  name: string;
  isDefault?: boolean;
  isMandatory?: boolean;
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

/**
 * Lists installed languages from the Management API.
 * Fail soft to an empty list when the request is unavailable.
 */
export async function fetchContentStudioLanguages(
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioLanguage[]> {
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
    if (!response.ok) return [];

    const payload = (await response.json()) as LanguagePayload;
    const rows = Array.isArray(payload) ? payload : Array.isArray(payload.items) ? payload.items : [];
    return rows
      .map((row) => ({
        isoCode: (row.isoCode ?? "").trim(),
        name: (row.name ?? row.isoCode ?? "").trim(),
        isDefault: row.isDefault,
        isMandatory: row.isMandatory,
      }))
      .filter((row) => row.isoCode.length > 0);
  } catch {
    return [];
  }
}
