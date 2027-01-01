import { FormsError } from "../api/inqivo-forms.js";
import type { WorkflowExecutionFilters, WorkflowExecutionState, WorkflowFailureCode } from "../api/inqivo-workflows.js";

export const EXECUTION_PAGE_SIZE = 25;
const dates = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short", timeZone: "UTC" });

export function executionDate(value: string | null): string {
  if (!value) return "—";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "Unavailable" : dates.format(date);
}

export function executionStateLabel(state: WorkflowExecutionState): string {
  switch (state) {
    case "pending": return "Pending";
    case "running": return "Running";
    case "succeeded": return "Succeeded";
    case "deadLettered": return "Dead-lettered";
    default: return "Unavailable";
  }
}

export function executionFailureLabel(code: WorkflowFailureCode | null): string {
  switch (code) {
    case null: return "—";
    case "retryable": return "Retryable failure";
    case "permanent": return "Permanent failure";
    case "attemptsExhausted": return "Attempt limit reached";
    case "invalidStoredDefinition": return "Stored configuration unavailable";
    case "emailDispatchStarted": return "Email dispatch started";
    case "emailOutcomeUnknown": return "Email outcome unknown — not retried";
    case "webhookDispatchStarted": return "Webhook dispatch started";
    case "webhookOutcomeUnknown": return "Webhook outcome unknown — not retried";
    default: return "Unavailable";
  }
}

export function validExecutionFilters(filters: WorkflowExecutionFilters): boolean {
  return (!filters.executionId || (/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(filters.executionId)
    && filters.executionId !== "00000000-0000-0000-0000-000000000000"))
    && (!filters.from || !filters.before || filters.from < filters.before);
}

export function diagnosticsError(error: unknown): string {
  switch (error instanceof FormsError ? error.kind : "failed") {
    case "unauthorized": return "Your session has expired. Sign in again.";
    case "forbidden": return "You do not have permission or the applicable licence to view workflow execution history for this form.";
    case "invalid": return "Check the execution ID, dates and filters.";
    case "notFound": return "This form or execution is no longer available.";
    case "conflict": return "Execution metadata has changed or is unavailable. Refresh or narrow the history using an exact execution ID.";
    default: return "Execution history could not be loaded. Refresh to try again.";
  }
}
