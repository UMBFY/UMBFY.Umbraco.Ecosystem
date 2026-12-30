import type { InqivoAuthConfig } from "./inqivo-status.js";
import { FormsError, type PageResult, type SiteRoot } from "./inqivo-forms.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/submissions";
export const EXPORT_MAX_SUBMISSIONS = 1000;
export const EXPORT_MAX_BYTES = 10 * 1024 * 1024;
export interface SubmissionSummary {
  id: string; formId: string; formVersionId: string; formName: string; versionNumber: number; acceptedUtc: string;
}
export interface SubmissionField { fieldId: string; label: string; kind: string; values: string[] }
export interface SubmissionConsent { fieldId: string; granted: boolean; label: string; helpText: string }
export interface SubmissionDetail { summary: SubmissionSummary; fields: SubmissionField[]; consents: SubmissionConsent[] }
export interface SubmissionErasureEvent { id: string; actorKey: string; deletedUtc: string }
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

export function exportError(error: unknown): string {
  if (!(error instanceof FormsError)) return "Unable to export submissions. Please try again.";
  if (error.code === "exportLimit") return "Export exceeds 1,000 submissions or 10 MiB. Narrow the date filters and try again.";
  if (error.kind === "forbidden") return "You do not have permission to export submissions.";
  if (error.kind === "conflict") return "An original submission is unavailable. Nothing was exported.";
  if (error.kind === "invalid") return "Select a form and apply a valid date range before exporting.";
  if (error.kind === "unauthorized") return inboxError(error);
  return "Unable to export submissions. Please try again.";
}

export class InqivoSubmissionsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request(path: string, signal: AbortSignal, accept = "application/json", body?: object): Promise<Response> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method: body ? "POST" : "GET", credentials: this.config.credentials ?? "include", signal, cache: "no-store",
      headers: { Accept: accept, Authorization: `Bearer ${token}`, ...(body ? { "Content-Type": "application/json" } : {}) },
      ...(body ? { body: JSON.stringify(body) } : {}),
    });
    // Do not read/log server error bodies, which might accidentally contain private data.
    if (response.status === 413) throw new FormsError("invalid", [], "exportLimit");
    if (!response.ok) throw new FormsError(response.status === 401 ? "unauthorized" :
      response.status === 403 ? "forbidden" : response.status === 400 ? "invalid" :
      response.status === 404 ? "notFound" : response.status === 409 ? "conflict" : "failed");
    return response;
  }
  async #get<T>(path: string, signal: AbortSignal): Promise<T> {
    return await (await this.#request(path, signal)).json() as T;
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
  exportAccess(root: string, signal: AbortSignal) {
    return this.#get<{ allowed: boolean }>(`/${encodeURIComponent(root)}/export-access`, signal);
  }
  async exportCsv(root: string, filters: InboxFilters, signal: AbortSignal): Promise<Blob> {
    if (!filters.formId) throw new FormsError("invalid");
    const query = new URLSearchParams({ formId: filters.formId });
    if (filters.from) query.set("from", filters.from);
    if (filters.before) query.set("before", filters.before);
    const response = await this.#request(`/${encodeURIComponent(root)}/export?${query}`, signal, "text/csv");
    if (!(response.headers.get("content-type") ?? "").toLowerCase().startsWith("text/csv"))
      throw new FormsError("failed");
    if (Number(response.headers.get("content-length")) > EXPORT_MAX_BYTES)
      throw new FormsError("invalid", [], "exportLimit");
    // Bound the browser buffer even if a proxy omitted or misreported Content-Length.
    const reader = response.body?.getReader();
    if (!reader) throw new FormsError("failed");
    const parts: Uint8Array<ArrayBuffer>[] = [];
    let total = 0;
    try {
      while (true) {
        signal.throwIfAborted();
        const { done, value } = await reader.read();
        if (done) break;
        total += value.byteLength;
        if (total > EXPORT_MAX_BYTES) throw new FormsError("invalid", [], "exportLimit");
        parts.push(new Uint8Array(value));
      }
      signal.throwIfAborted();
      return new Blob(parts, { type: "text/csv;charset=utf-8" });
    } finally {
      await reader.cancel().catch(() => undefined);
      reader.releaseLock();
    }
  }
  deleteAccess(root: string, signal: AbortSignal) {
    return this.#get<{ allowed: boolean }>(`/${encodeURIComponent(root)}/delete-access`, signal);
  }
  deletionHistory(root: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#get<PageResult<SubmissionErasureEvent>>(`/${encodeURIComponent(root)}/deletion-history?page=${page}&pageSize=${pageSize}`, signal);
  }
  async erase(root: string, formId: string, submissionId: string, signal: AbortSignal): Promise<void> {
    if (!root || !formId || !submissionId) throw new FormsError("invalid");
    await this.#request(`/${encodeURIComponent(root)}/${encodeURIComponent(submissionId)}/erase`, signal,
      "application/json", { formId, confirmed: true });
  }
  detail(root: string, id: string, signal: AbortSignal) {
    return this.#get<SubmissionDetail>(`/${encodeURIComponent(root)}/${encodeURIComponent(id)}`, signal);
  }
}
