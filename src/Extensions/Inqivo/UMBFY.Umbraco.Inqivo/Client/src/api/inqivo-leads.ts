import type { InqivoAuthConfig } from "./inqivo-status.js";
import { FormsError, type PageResult, type SiteRoot } from "./inqivo-forms.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/leads";
export const leadStatuses = ["new", "contacted", "qualified", "won", "lost"] as const;
export type LeadStatus = typeof leadStatuses[number];
export type LeadRecordKind = "contacts" | "opportunities";
export interface ContactSummary { id: string; displayName: string; updatedUtc: string }
export interface ContactDetail extends ContactSummary { email: string | null; phone: string | null; sourceOwned?: boolean }
export interface LeadRecord extends ContactSummary { contactId: string | null; status: LeadStatus; revision: number; sourceOwned?: boolean; hasAssignment?: boolean; assignedToMe?: boolean; followUpDate?: string | null }
export type LeadWorkFilter = "all" | "mine" | "unassigned" | "upcoming" | "overdue";
export interface LeadAssignee { key: string; displayName: string }
export interface LeadWork { hasAssignment: boolean; assigneeKey: string | null; assigneeName: string | null; followUpDate: string | null }
export interface LeadNote { id: string; actorKey: string; body: string; createdUtc: string }
export interface LeadErasure { id: string; actorKey: string; kind: "lead" | "contact" | "note"; occurredUtc: string }
export interface LeadCapabilities { canManage: boolean; canDelete: boolean; canReadSubmissions: boolean; crmEnabled: boolean }
export interface LeadPrivacyMatch { kind: "contact" | "lead" | "note"; id: string; expectedUpdatedUtc: string | null; expectedRevision: number | null; leadId: string | null }
export interface LeadPrivacyResult { items: LeadPrivacyMatch[]; truncated: boolean }
export interface LeadActivity { id: string; revision: number; actorKey: string; kind: "created" | "statusChanged" | "assignmentChanged" | "followUpChanged" | "noteAdded" | "noteRemoved" | "workflowCreated"; previousStatus: LeadStatus | null; currentStatus: LeadStatus; occurredUtc: string }
export interface LeadSubmission { submissionId: string; formId: string; formName: string; acceptedUtc: string }
export const statusLabel = (status: LeadStatus) => status.charAt(0).toUpperCase() + status.slice(1);

export class InqivoLeadsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request<T>(path: string, signal: AbortSignal, payload?: object): Promise<T> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method: payload ? "POST" : "GET", credentials: this.config.credentials ?? "include", cache: "no-store", signal,
      headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...(payload ? { "Content-Type": "application/json" } : {}) },
      ...(payload ? { body: JSON.stringify(payload) } : {}),
    });
    if (!response.ok) throw new FormsError(response.status === 401 ? "unauthorized" :
      response.status === 403 ? "forbidden" : response.status === 404 ? "notFound" :
      response.status === 409 ? "conflict" : response.status === 400 || response.status === 413 ? "invalid" : "failed");
    return response.status === 204 ? undefined as T : await response.json() as T;
  }

  sites(page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<SiteRoot>>(`/sites?page=${page}&pageSize=${pageSize}`, signal);
  }
  access(root: string, signal: AbortSignal) { return this.#request<LeadCapabilities>(`/${encodeURIComponent(root)}/access`, signal); }
  privacyLookup(root: string, recordId: string | null, email: string | null, signal: AbortSignal) {
    return this.#request<LeadPrivacyResult>(`/${encodeURIComponent(root)}/privacy/lookup`, signal, { recordId, email });
  }
  contacts(root: string, page: number, pageSize: number, search: string, signal: AbortSignal) {
    return this.#request<PageResult<ContactSummary>>(this.#path(root, "contacts") + "/search", signal, { page, pageSize, search, status: null });
  }
  leads(root: string, page: number, pageSize: number, search: string, status: LeadStatus | null, signal: AbortSignal, workFilter: LeadWorkFilter = "all") {
    return this.#request<PageResult<LeadRecord>>(this.#path(root, "opportunities") + "/search", signal, { page, pageSize, search, status, workFilter });
  }
  contact(root: string, id: string, signal: AbortSignal) {
    return this.#request<ContactDetail>(this.#path(root, "contacts", id), signal);
  }
  lead(root: string, id: string, signal: AbortSignal) {
    return this.#request<LeadRecord>(this.#path(root, "opportunities", id), signal);
  }
  createContact(root: string, displayName: string, email: string | null, phone: string | null, signal: AbortSignal) {
    return this.#request<ContactDetail>(this.#path(root, "contacts"), signal, { displayName, email, phone });
  }
  updateContact(root: string, id: string, expectedUpdatedUtc: string, displayName: string, email: string | null, phone: string | null, signal: AbortSignal) {
    return this.#request<ContactDetail>(this.#path(root, "contacts", id) + "/update", signal, { expectedUpdatedUtc, displayName, email, phone });
  }
  createLead(root: string, displayName: string, contactId: string | null, signal: AbortSignal) {
    return this.#request<LeadRecord>(this.#path(root, "opportunities"), signal, { displayName, contactId });
  }
  updateLead(root: string, id: string, expectedRevision: number, displayName: string, contactId: string | null, status: LeadStatus, signal: AbortSignal) {
    return this.#request<LeadRecord>(this.#path(root, "opportunities", id) + "/update", signal, { expectedRevision, displayName, contactId, status });
  }
  activity(root: string, id: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<LeadActivity>>(this.#path(root, "opportunities", id) + `/activity?page=${page}&pageSize=${pageSize}`, signal);
  }
  submissions(root: string, id: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<LeadSubmission>>(this.#path(root, "opportunities", id) + `/submissions?page=${page}&pageSize=${pageSize}`, signal);
  }
  associate(root: string, id: string, formId: string, submissionId: string, link: boolean, signal: AbortSignal) {
    return this.#request<void>(this.#path(root, "opportunities", id) + (link ? "/link" : "/unlink"), signal, { formId, submissionId, confirmed: true });
  }
  eraseContact(root: string, id: string, expectedUpdatedUtc: string, signal: AbortSignal) {
    return this.#request<void>(this.#path(root, "contacts", id) + "/erase", signal, { expectedUpdatedUtc, confirmed: true });
  }
  eraseLead(root: string, id: string, expectedRevision: number, signal: AbortSignal) {
    return this.#request<void>(this.#path(root, "opportunities", id) + "/erase", signal, { expectedRevision, confirmed: true });
  }
  assignees(root: string, search: string, signal: AbortSignal) {
    return this.#request<{ items: LeadAssignee[]; truncated: boolean }>(`/${encodeURIComponent(root)}/assignees/search`, signal, { search });
  }
  work(root: string, id: string, signal: AbortSignal) {
    return this.#request<LeadWork>(this.#path(root, "opportunities", id) + "/work", signal);
  }
  assign(root: string, id: string, expectedRevision: number, userKey: string | null, signal: AbortSignal) {
    return this.#request<LeadRecord>(this.#path(root, "opportunities", id) + "/assignment", signal, { expectedRevision, userKey, confirmed: true });
  }
  followUp(root: string, id: string, expectedRevision: number, followUpDate: string | null, signal: AbortSignal) {
    return this.#request<LeadRecord>(this.#path(root, "opportunities", id) + "/follow-up", signal, { expectedRevision, followUpDate });
  }
  notes(root: string, id: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<LeadNote>>(this.#path(root, "opportunities", id) + `/notes?page=${page}&pageSize=${pageSize}`, signal);
  }
  addNote(root: string, id: string, expectedRevision: number, body: string, signal: AbortSignal) {
    return this.#request<LeadRecord>(this.#path(root, "opportunities", id) + "/notes", signal, { expectedRevision, body });
  }
  eraseNote(root: string, id: string, noteId: string, expectedRevision: number, signal: AbortSignal) {
    return this.#request<LeadRecord | undefined>(this.#path(root, "opportunities", id) + `/notes/${encodeURIComponent(noteId)}/erase`, signal, { expectedRevision, confirmed: true });
  }
  erasures(root: string, page: number, pageSize: number, signal: AbortSignal) {
    return this.#request<PageResult<LeadErasure>>(`/${encodeURIComponent(root)}/erasure-history?page=${page}&pageSize=${pageSize}`, signal);
  }
  #path(root: string, kind: LeadRecordKind, id?: string) {
    return `/${encodeURIComponent(root)}/${kind}${id ? "/" + encodeURIComponent(id) : ""}`;
  }
}

export function leadError(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You do not have permission for this operation on this site.";
    case "notFound": return "The record is no longer available.";
    case "conflict": return "The record has changed, is already associated, is workflow-owned, or still has linked leads. Refresh before trying again.";
    case "invalid": return "Check the required fields and field lengths.";
    default: return "Unable to confirm the request. Refresh before trying again.";
  }
}
