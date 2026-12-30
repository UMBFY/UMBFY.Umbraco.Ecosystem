import type { InqivoAuthConfig } from "./inqivo-status.js";
import { FormsError, type PageResult, type SiteRoot } from "./inqivo-forms.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/submissions";
export interface SubmissionSummary {
  id: string; formId: string; formVersionId: string; formName: string; versionNumber: number; acceptedUtc: string;
}
export interface SubmissionField { fieldId: string; label: string; kind: string; values: string[] }
export interface SubmissionConsent { fieldId: string; granted: boolean; label: string; helpText: string }
export interface SubmissionDetail { summary: SubmissionSummary; fields: SubmissionField[]; consents: SubmissionConsent[] }
export interface InboxFilters { formId: string; from: string; before: string }

export function inboxError(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You do not have permission to read submissions. Ask your administrator to check your Inqivo submission group and site access.";
    case "invalid": return "Check the selected filters and date range.";
    case "notFound": return "This submission is no longer available.";
    case "conflict": return "The original submission or its published version is unavailable.";
    default: return "Unable to load submissions. Please refresh and try again.";
  }
}

export class InqivoSubmissionsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #get<T>(path: string, signal: AbortSignal): Promise<T> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method: "GET", credentials: this.config.credentials ?? "include", signal, cache: "no-store",
      headers: { Accept: "application/json", Authorization: `Bearer ${token}` },
    });
    // Do not read/log server error bodies, which might accidentally contain private data.
    if (!response.ok) throw new FormsError(response.status === 401 ? "unauthorized" :
      response.status === 403 ? "forbidden" : response.status === 400 ? "invalid" :
      response.status === 404 ? "notFound" : response.status === 409 ? "conflict" : "failed");
    return await response.json() as T;
  }
  sites(page: number, pageSize: number, signal: AbortSignal) {
    return this.#get<PageResult<SiteRoot>>(`/sites?page=${page}&pageSize=${pageSize}`, signal);
  }
  list(root: string, page: number, pageSize: number, filters: InboxFilters, signal: AbortSignal) {
    const query = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (filters.formId) query.set("formId", filters.formId);
    if (filters.from) query.set("from", filters.from);
    if (filters.before) query.set("before", filters.before);
    return this.#get<PageResult<SubmissionSummary>>(`/${encodeURIComponent(root)}?${query}`, signal);
  }
  detail(root: string, id: string, signal: AbortSignal) {
    return this.#get<SubmissionDetail>(`/${encodeURIComponent(root)}/${encodeURIComponent(id)}`, signal);
  }
}
