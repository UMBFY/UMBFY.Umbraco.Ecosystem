import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { ResourceKind } from "./discussions-api.js";
import type { EditorialTask } from "./editorial-task.model.js";

export interface TaskResource {
  kind: ResourceKind;
  key: string;
  name?: string;
}
export interface EditorialTaskModalData {
  resource?: TaskResource;
  threadKey?: string;
  version?: number;
  task?: EditorialTask;
  initialCulture?: string | null;
  existingScope?: string;
}
export interface EditorialTaskModalValue { threadKey?: string; resourceCulture?: string | null }
export const EDITORIAL_TASK_MODAL_ALIAS = "UMBFY.Collaboration.EditorialTask";
export const EDITORIAL_TASK_MODAL = new UmbModalToken<EditorialTaskModalData, EditorialTaskModalValue>(
  EDITORIAL_TASK_MODAL_ALIAS, { modal: { type: "sidebar", size: "medium" } });
