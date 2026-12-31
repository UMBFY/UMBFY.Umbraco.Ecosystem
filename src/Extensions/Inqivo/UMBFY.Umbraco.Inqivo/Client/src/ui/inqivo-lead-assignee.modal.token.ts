import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { LeadAssignee } from "../api/inqivo-leads.js";
import { INQIVO_LEAD_ASSIGNEE_MODAL_ALIAS } from "../constants.js";

export interface LeadAssigneeModalData { root: string; ownerSignal: AbortSignal }
export interface LeadAssigneeModalValue { assignee: LeadAssignee }
export const INQIVO_LEAD_ASSIGNEE_MODAL = new UmbModalToken<LeadAssigneeModalData, LeadAssigneeModalValue>(
  INQIVO_LEAD_ASSIGNEE_MODAL_ALIAS, { modal: { type: "sidebar", size: "small" } });
