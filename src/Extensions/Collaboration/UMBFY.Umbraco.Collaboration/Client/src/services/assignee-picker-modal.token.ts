import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export interface Assignee {
  key: string;
  displayName: string;
  userGroups: string[];
}
export interface AssigneePage {
  items: Assignee[];
  next: string | null;
  truncated: boolean;
}
export interface AssigneePickerModalData {
  /** Resource path from resourcePath(). */
  path: string;
  /** Field or thread the assignee must also be able to read, as a query string. */
  query: string;
  selected?: Assignee;
}
export interface AssigneePickerModalValue { assignee?: Assignee }
export const ASSIGNEE_PICKER_MODAL_ALIAS = "UMBFY.Collaboration.AssigneePicker";
export const ASSIGNEE_PICKER_MODAL = new UmbModalToken<AssigneePickerModalData, AssigneePickerModalValue>(
  ASSIGNEE_PICKER_MODAL_ALIAS, { modal: { type: "sidebar", size: "small" } });
