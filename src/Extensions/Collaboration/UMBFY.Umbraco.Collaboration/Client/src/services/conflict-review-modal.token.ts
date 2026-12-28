import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { ReviewComparison } from "./conflict-review.model.js";

export interface ConflictReviewResult {
  comparison?: ReviewComparison;
  message?: string;
  resourceName?: string;
  dirty?: boolean;
}
export interface ConflictReviewModalData {
  load: () => Promise<ConflictReviewResult>;
  reload: () => Promise<boolean>;
  isCurrent: () => boolean;
  subscribe: (invalidate: () => void) => () => void;
}
export const CONFLICT_REVIEW_MODAL_ALIAS = "UMBFY.Collaboration.ConflictReview";
export const CONFLICT_REVIEW_MODAL = new UmbModalToken<ConflictReviewModalData, { reloaded: boolean }>(
  CONFLICT_REVIEW_MODAL_ALIAS, { modal: { type: "sidebar", size: "large" } });
