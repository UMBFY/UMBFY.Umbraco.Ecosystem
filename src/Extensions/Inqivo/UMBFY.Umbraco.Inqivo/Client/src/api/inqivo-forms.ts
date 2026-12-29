import type { InqivoAuthConfig } from "./inqivo-status.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/forms";
export interface PageResult<T> { total: number; items: T[] }
export interface SiteRoot { key: string; name: string }
export interface FormSummary {
  id: string; siteRootKey: string; displayName: string; revision: number;
  publishedVersionNumber: number | null; createdUtc: string; updatedUtc: string; archivedUtc: string | null;
}
export type FormFieldKind = "shortText" | "longText" | "email" | "telephone" | "number" | "date" | "checkbox" | "select" | "radio" | "checkboxes" | "consent";
export interface FormOption { id: string; label: string }
export interface FormField { id: string; kind: FormFieldKind; label: string; required: boolean; helpText: string; options: FormOption[] }
export interface FormDefinition { submitLabel: string; successMessage: string; fields: FormField[] }
export interface FormDraft { summary: FormSummary; definition: FormDefinition }
export type TemplateKey = "blank" | "contact" | "lead-inquiry";
export type FormErrorKind = "unauthorized" | "forbidden" | "invalid" | "conflict" | "notFound" | "failed";
export class FormsError extends Error {
  constructor(readonly kind: FormErrorKind) { super(kind); this.name = "InqivoFormsError"; }
}

export function formsErrorMessage(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You no longer have access to this site or Inqivo.";
    case "invalid": return "The supplied form details are invalid. Check the name and template.";
    case "conflict": return "The form has changed or is archived. Refresh before continuing.";
    case "notFound": return "The form could not be found.";
    default: return "Unable to complete the request. Refresh to check the current state before retrying.";
  }
}

export class InqivoFormsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request<T>(path: string, signal: AbortSignal, payload?: object): Promise<T> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    // Browser fetch must be called without the client instance as its receiver.
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method: payload ? "POST" : "GET",
      credentials: this.config.credentials ?? "include",
      headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...(payload ? { "Content-Type": "application/json" } : {}) },
      body: payload ? JSON.stringify(payload) : undefined,
      signal, cache: "no-store",
    });
    if (!response.ok) {
      const kind: FormErrorKind = response.status === 401 ? "unauthorized" : response.status === 403 ? "forbidden"
        : response.status === 400 || response.status === 413 ? "invalid" : response.status === 409 ? "conflict"
          : response.status === 404 ? "notFound" : "failed";
      throw new FormsError(kind);
    }
    return await response.json() as T;
  }
  sites(page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<SiteRoot>>(`/sites?page=${page}&pageSize=${pageSize}`, signal);
  }
  list(root: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<FormSummary>>(`/${encodeURIComponent(root)}?page=${page}&pageSize=${pageSize}`, signal);
  }
  create(root: string, displayName: string, templateKey: TemplateKey, signal: AbortSignal) {
    return this.#request<FormDraft>(`/${encodeURIComponent(root)}`, signal, { displayName, templateKey });
  }
}
