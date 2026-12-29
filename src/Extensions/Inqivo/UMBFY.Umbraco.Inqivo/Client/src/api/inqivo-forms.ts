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
export interface FormVersionSummary { id: string; number: number; displayName: string; publishedUtc: string }
export interface FormVersion { summary: FormVersionSummary; definition: FormDefinition }
export type TemplateKey = "blank" | "contact" | "lead-inquiry";
export interface FormIssue { path: string; code: string }
export type FormErrorKind = "unauthorized" | "forbidden" | "invalid" | "conflict" | "notFound" | "failed";
export class FormsError extends Error {
  constructor(readonly kind: FormErrorKind, readonly issues: FormIssue[] = [], readonly code?: string) { super(kind); this.name = "InqivoFormsError"; }
}

export function formsErrorMessage(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You no longer have access to this site or Inqivo.";
    case "invalid": return "The supplied form details are invalid. Check the form settings and field values.";
    case "conflict": return "The form has changed or is archived. Refresh before continuing.";
    case "notFound": return "The form could not be found.";
    default: return "Unable to complete the request. Refresh to check the current state before retrying.";
  }
}

export class InqivoFormsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request<T>(path: string, signal: AbortSignal, method = "GET", payload?: object): Promise<T> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    // Browser fetch must be called without the client instance as its receiver.
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method,
      credentials: this.config.credentials ?? "include",
      headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...(payload ? { "Content-Type": "application/json" } : {}) },
      body: payload ? JSON.stringify(payload) : undefined,
      signal, cache: "no-store",
    });
    if (!response.ok) {
      const kind: FormErrorKind = response.status === 401 ? "unauthorized" : response.status === 403 ? "forbidden"
        : response.status === 400 || response.status === 413 ? "invalid" : response.status === 409 ? "conflict"
          : response.status === 404 ? "notFound" : "failed";
      // Only consume the known code/path contract. Never display raw problem details, messages or submitted values.
      let issues: FormIssue[] = [];
      let code: string | undefined;
      if (kind === "invalid" || kind === "conflict") {
        try {
          const value = await response.json() as { code?: unknown; issues?: unknown };
          if (["revisionConflict", "archived", "storedDefinitionUnavailable"].includes(String(value?.code))) code = String(value.code);
          if (Array.isArray(value?.issues)) issues = value.issues.slice(0, 100).filter(isFormIssue);
        } catch { /* Non-contract HTTP errors use the generic safe message. */ }
      }
      throw new FormsError(kind, issues, code);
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
    return this.#request<FormDraft>(`/${encodeURIComponent(root)}`, signal, "POST", { displayName, templateKey });
  }
  get(root: string, formId: string, signal: AbortSignal) {
    return this.#request<FormDraft>(formPath(root, formId), signal);
  }
  save(root: string, formId: string, expectedRevision: number, displayName: string, definition: FormDefinition, signal: AbortSignal) {
    return this.#request<FormDraft>(formPath(root, formId), signal, "PUT", { expectedRevision, displayName, definition });
  }
  publish(root: string, formId: string, expectedRevision: number, signal: AbortSignal) {
    return this.#request<FormDraft>(formPath(root, formId) + "/publish", signal, "POST", { expectedRevision });
  }
  archive(root: string, formId: string, expectedRevision: number, signal: AbortSignal) {
    return this.#request<FormDraft>(formPath(root, formId) + "/archive", signal, "POST", { expectedRevision });
  }
  versions(root: string, formId: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<FormVersionSummary>>(formPath(root, formId) + `/versions?page=${page}&pageSize=${pageSize}`, signal);
  }
  version(root: string, formId: string, number: number, signal: AbortSignal) {
    return this.#request<FormVersion>(formPath(root, formId) + `/versions/${encodeURIComponent(number)}`, signal);
  }
}

function formPath(root: string, formId: string): string {
  return `/${encodeURIComponent(root)}/${encodeURIComponent(formId)}`;
}

const issueCodes = new Set(["required", "tooLong", "invalidText", "tooMany", "publishRequiresField", "invalidOrDuplicateId",
  "unsupportedKind", "choiceRequiresOption", "unexpectedOptions", "duplicateOptionLabel", "fieldKindChangeRequiresNewId", "tooLarge"]);

function isFormIssue(value: unknown): value is FormIssue {
  if (!value || typeof value !== "object") return false;
  const { path, code } = value as Partial<FormIssue>;
  return typeof path === "string" && /^(displayName|submitLabel|successMessage|definition|fields(?:\[\d{1,3}\](?:\.(?:id|kind|label|helpText|options(?:\[\d{1,3}\](?:\.(?:id|label))?)?))?)?)$/.test(path)
    && typeof code === "string" && issueCodes.has(code);
}
