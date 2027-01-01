import type { WorkflowAction, WorkflowField, WorkflowInput, WorkflowProvider } from "../api/inqivo-workflows.js";

export const WORKFLOW_ACTION_LIMIT = 20;
export function workflowActionName(alias: string): string {
  switch (alias) {
    case "confirmation-email": return "Send confirmation email";
    case "notification-email": return "Send notification email";
    case "create-lead": return "Create lead";
    case "webhook": return "Send webhook";
    default: return alias.replaceAll("-", " ");
  }
}

export function eligibleFields(input: WorkflowInput, fields: WorkflowField[]): WorkflowField[] {
  return fields.filter(field => input.allowedKinds.includes(field.kind));
}

export function validWorkflow(actions: WorkflowAction[], providers: WorkflowProvider[], fields: WorkflowField[]): boolean {
  if (actions.length > WORKFLOW_ACTION_LIMIT || new Set(actions.map(action => action.id)).size !== actions.length) return false;
  return actions.every(action => {
    const provider = providers.find(item => item.alias === action.providerAlias);
    if (!action.id || !provider || action.bindings.length > 20 || new Set(action.bindings.map(binding => binding.name)).size !== action.bindings.length) return false;
    return action.bindings.every(binding => {
      const input = provider.inputs.find(item => item.name === binding.name);
      return !!input && eligibleFields(input, fields).some(field => field.id === binding.fieldId);
    }) && provider.inputs.every(input => !input.required || action.bindings.some(binding => binding.name === input.name));
  });
}

export function shiftWorkflowAction(actions: WorkflowAction[], id: string, direction: -1 | 1): WorkflowAction[] {
  const index = actions.findIndex(action => action.id === id);
  const target = index + direction;
  if (index < 0 || target < 0 || target >= actions.length) return actions;
  const next = [...actions];
  [next[index], next[target]] = [next[target], next[index]];
  return next;
}

export function workflowDirty(actions: WorkflowAction[], saved: WorkflowAction[]): boolean {
  return JSON.stringify(actions) !== JSON.stringify(saved);
}
