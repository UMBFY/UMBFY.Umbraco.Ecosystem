import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { INQIVO_LEAD_RECORD_MODAL_ALIAS } from "../constants.js";
import type { LeadRecordKind } from "../api/inqivo-leads.js";

export interface LeadRecordModalData { root: string; kind: LeadRecordKind; id?: string; ownerSignal: AbortSignal }
export interface LeadRecordModalValue { refresh: boolean }
export const INQIVO_LEAD_RECORD_MODAL = new UmbModalToken<LeadRecordModalData, LeadRecordModalValue>(
  INQIVO_LEAD_RECORD_MODAL_ALIAS, { modal: { type: "sidebar", size: "large" } });
