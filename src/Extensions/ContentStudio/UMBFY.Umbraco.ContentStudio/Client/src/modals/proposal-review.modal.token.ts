import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS } from "../constants.js";

export type ProposalReviewModalData = {
  proposalId: string;
};

export type ProposalReviewModalValue = {
  closed: boolean;
};

export const CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL = new UmbModalToken<
  ProposalReviewModalData,
  ProposalReviewModalValue
>(CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "large",
  },
});
