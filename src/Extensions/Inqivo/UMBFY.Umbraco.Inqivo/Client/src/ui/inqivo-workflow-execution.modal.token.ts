import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { INQIVO_WORKFLOW_EXECUTION_MODAL_ALIAS } from "../constants.js";

export interface WorkflowExecutionModalData { root: string; formId: string; executionId: string; ownerSignal: AbortSignal }
export interface WorkflowExecutionModalValue { denied?: "unauthorized" | "forbidden"; refresh?: boolean }

export const INQIVO_WORKFLOW_EXECUTION_MODAL = new UmbModalToken<WorkflowExecutionModalData, WorkflowExecutionModalValue>(
  INQIVO_WORKFLOW_EXECUTION_MODAL_ALIAS, { modal: { type: "sidebar", size: "large" } });
