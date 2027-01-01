import type { InqivoAuthConfig } from "./inqivo-status.js";
import { FormsError, type FormErrorKind, type FormFieldKind } from "./inqivo-forms.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/workflows";
export interface WorkflowField { id: string; label: string; kind: FormFieldKind }
export interface WorkflowInput { name: string; required: boolean; allowedKinds: FormFieldKind[] }
export interface WorkflowProvider { alias: string; inputs: WorkflowInput[] }
export interface WorkflowBinding { name: string; fieldId: string }
export interface WorkflowAction { id: string; providerAlias: string; bindings: WorkflowBinding[] }
export interface WorkflowDesigner {
  formId: string; siteRootKey: string; archived: boolean; formVersionId: string | null; formVersionNumber: number | null;
  latestWorkflowVersion: number; latestWorkflowFormVersionId: string | null; hasCurrentConfiguration: boolean;
  canManage: boolean; fields: WorkflowField[]; providers: WorkflowProvider[]; actions: WorkflowAction[]; deliveryEnabled: boolean; leadAutomationEnabled: boolean; webhookDeliveryEnabled: boolean; configurationLocked: boolean; paidActionsRestricted: boolean;
}
export interface WorkflowVersion { id: string; formVersionId: string; versionNumber: number }

export type WorkflowExecutionState = "pending" | "running" | "succeeded" | "deadLettered";
export type WorkflowFailureCode = "retryable" | "permanent" | "attemptsExhausted" | "invalidStoredDefinition" | "emailDispatchStarted" | "emailOutcomeUnknown" | "webhookDispatchStarted" | "webhookOutcomeUnknown";
export interface WorkflowExecution {
  id: string; formVersionNumber: number; workflowVersionNumber: number; state: WorkflowExecutionState;
  attemptCount: number; createdUtc: string; updatedUtc: string; completedUtc: string | null; failureCode: WorkflowFailureCode | null;
}
export interface WorkflowExecutionStep {
  number: number; providerAlias: string | null; state: WorkflowExecutionState; attemptCount: number;
  updatedUtc: string; completedUtc: string | null; failureCode: WorkflowFailureCode | null;
}
export interface WorkflowExecutionDetail { execution: WorkflowExecution; configurationAvailable: boolean; steps: WorkflowExecutionStep[] }
export interface WorkflowExecutionPage { total: number; items: WorkflowExecution[] }
export interface WorkflowExecutionFilters { state?: WorkflowExecutionState; executionId?: string; from?: string; before?: string }

export class InqivoWorkflowsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request<T>(path: string, signal: AbortSignal, payload?: object): Promise<T> {
    const token = await this.config.token();
    signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method: payload ? "POST" : "GET", credentials: this.config.credentials ?? "include",
      headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...(payload ? { "Content-Type": "application/json" } : {}) },
      body: payload ? JSON.stringify(payload) : undefined, cache: "no-store", signal,
    });
    if (!response.ok) {
      const kind: FormErrorKind = response.status === 401 ? "unauthorized" : response.status === 403 ? "forbidden"
        : response.status === 400 || response.status === 413 ? "invalid" : response.status === 409 ? "conflict"
          : response.status === 404 ? "notFound" : "failed";
      // Do not expose raw server problem details.
      throw new FormsError(kind);
    }
    return await response.json() as T;
  }

  get(root: string, formId: string, signal: AbortSignal) {
    return this.#request<WorkflowDesigner>(formPath(root, formId), signal);
  }
  executions(root: string, formId: string, page: number, pageSize: number, filters: WorkflowExecutionFilters, signal: AbortSignal) {
    const query = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (filters.state) query.set("state", filters.state);
    if (filters.executionId) query.set("executionId", filters.executionId);
    if (filters.from) query.set("from", filters.from);
    if (filters.before) query.set("before", filters.before);
    return this.#request<WorkflowExecutionPage>(formPath(root, formId) + "/executions?" + query.toString(), signal);
  }
  execution(root: string, formId: string, executionId: string, signal: AbortSignal) {
    return this.#request<WorkflowExecutionDetail>(formPath(root, formId) + "/executions/" + encodeURIComponent(executionId), signal);
  }
  publish(root: string, formId: string, formVersionId: string, expectedWorkflowVersion: number, actions: WorkflowAction[], signal: AbortSignal) {
    return this.#request<WorkflowVersion>(formPath(root, formId) + "/publish", signal, { formVersionId, expectedWorkflowVersion, actions });
  }
}

function formPath(root: string, formId: string): string {
  return `/${encodeURIComponent(root)}/${encodeURIComponent(formId)}`;
}

export function workflowError(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You do not have permission or the applicable Inqivo Pro licence to access or manage workflows for this site.";
    case "invalid": return "Check the action types and field mappings. The workflow was not published.";
    case "conflict": return "The published form or workflow has changed, or the saved configuration is unavailable. Refresh before editing.";
    case "notFound": return "The form is unavailable or archived. Refresh to check its status.";
    default: return "The request could not be confirmed. Refresh to check the current workflow before retrying.";
  }
}
