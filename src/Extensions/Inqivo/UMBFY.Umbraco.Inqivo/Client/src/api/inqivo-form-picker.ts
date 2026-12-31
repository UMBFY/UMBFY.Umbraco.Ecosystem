import type { InqivoAuthConfig } from "./inqivo-status.js";
import { FormsError } from "./inqivo-forms.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/form-picker";
export type PickerContext = { documentKey: string; parentKey: null } | { documentKey: null; parentKey: string };
export interface FormPickerItem { id: string; displayName: string }
export interface FormPickerPage { items: FormPickerItem[]; hasMore: boolean }

export function canonicalFormKey(value: unknown): string | undefined {
  if (typeof value !== "string" || !/^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/i.test(value)
      || value === "00000000-0000-0000-0000-000000000000") return undefined;
  return value.toLowerCase();
}

// The parent is considered only for a new document in the native document workspace.
export function pickerContext(unique: unknown, isNew: boolean | undefined, parent: unknown): PickerContext | undefined {
  const key = canonicalFormKey(unique);
  if (isNew === false && key) return { documentKey: key, parentKey: null };
  const parentKey = canonicalFormKey(parent);
  if (isNew === true && parentKey) return { documentKey: null, parentKey };
  return undefined;
}

export function pickerError(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You do not have permission to select forms for this page.";
    case "notFound": return "The selected form is unavailable for this website.";
    case "invalid": return "The selection or search is invalid.";
    default: return "Unable to load published forms. Try again.";
  }
}

export class InqivoFormPickerApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request<T>(action: "search" | "resolve", body: object, signal: AbortSignal): Promise<T> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}/${action}`, {
      method: "POST", credentials: this.config.credentials ?? "include", cache: "no-store", signal,
      headers: { Accept: "application/json", Authorization: `Bearer ${token}`, "Content-Type": "application/json" },
      body: JSON.stringify(body),
    });
    if (!response.ok) throw new FormsError(response.status === 401 ? "unauthorized" : response.status === 403 ? "forbidden"
      : response.status === 404 ? "notFound" : response.status === 400 || response.status === 413 ? "invalid" : "failed");
    return await response.json() as T;
  }
  search(context: PickerContext, search: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<FormPickerPage>("search", { ...context, search, page, pageSize }, signal);
  }
  async resolve(context: PickerContext, formId: string, signal: AbortSignal) {
    const item = await this.#request<FormPickerItem>("resolve", { ...context, formId }, signal);
    if (canonicalFormKey(item.id) !== canonicalFormKey(formId) || !canonicalFormKey(item.id) || typeof item.displayName !== "string")
      throw new FormsError("failed");
    return item;
  }
}
