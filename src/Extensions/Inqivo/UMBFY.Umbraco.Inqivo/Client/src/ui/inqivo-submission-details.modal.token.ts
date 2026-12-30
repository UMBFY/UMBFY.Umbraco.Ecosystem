import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { INQIVO_SUBMISSION_DETAILS_MODAL_ALIAS } from "../constants.js";

export interface SubmissionDetailsModalData {
  root: string;
  submissionId: string;
  // In-memory lifecycle signal only; the sidebar must not outlive its inbox/site scope.
  ownerSignal: AbortSignal;
  // Notify the owner before an erasure request so even Escape/network ambiguity refreshes the inbox.
  onErasureAttempt: () => void;
}
export interface SubmissionDetailsModalValue {
  denied?: "unauthorized" | "forbidden";
  erased?: boolean;
  refresh?: boolean;
}

export const INQIVO_SUBMISSION_DETAILS_MODAL = new UmbModalToken<SubmissionDetailsModalData, SubmissionDetailsModalValue>(
  INQIVO_SUBMISSION_DETAILS_MODAL_ALIAS, { modal: { type: "sidebar", size: "large" } });
