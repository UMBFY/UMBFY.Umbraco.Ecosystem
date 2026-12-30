import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { WorkflowAction, WorkflowField, WorkflowProvider } from "../api/inqivo-workflows.js";
import { INQIVO_WORKFLOW_ACTION_MODAL_ALIAS } from "../constants.js";

export interface WorkflowActionModalData {
  action?: WorkflowAction;
  fields: WorkflowField[];
  providers: WorkflowProvider[];
  ownerSignal: AbortSignal;
}
export interface WorkflowActionModalValue { action: WorkflowAction }

export const INQIVO_WORKFLOW_ACTION_MODAL = new UmbModalToken<WorkflowActionModalData, WorkflowActionModalValue>(
  INQIVO_WORKFLOW_ACTION_MODAL_ALIAS, { modal: { type: "sidebar", size: "large" } });
