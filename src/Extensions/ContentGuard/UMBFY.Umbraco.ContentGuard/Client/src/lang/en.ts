export default {
  contentGuard: {
    whereUsed_title: "Where Used",
    whereUsed_summary: "This item is referenced by %0% locations.",
    whereUsed_summaryOne: "This item is referenced by 1 location.",
    whereUsed_emptyTitle: "No references found.",
    whereUsed_emptyDetail:
      "Content Guard did not find any indexed references to this item.",
    whereUsed_indexStaleWarning: "Dependency index may be out of date.",
    whereUsed_loading: "Loading references…",
    whereUsed_error: "Unable to load Where Used results.",
    whereUsed_open: "Open",
    whereUsed_previous: "Previous",
    whereUsed_next: "Next",
    whereUsed_pageStatus: "Showing %0%–%1% of %2%",
    whereUsed_statePublished: "Published",
    whereUsed_stateDraft: "Draft",
    whereUsed_stateTrashed: "Trashed",
    whereUsed_stateMissing: "Unavailable",
    whereUsed_culture: "Culture",
    whereUsed_segment: "Segment",
    whereUsed_property: "Property",
    whereUsed_dependencyType: "Type",
    whereUsed_dashboardReady: "Content Guard is installed and ready.",
    whereUsed_dashboardWhereUsedHint:
      "Open a content or media item and use the Where Used workspace view to see inbound references.",
    safeDelete_title: "Safe Delete",
    safeDelete_summary: "Review references before deleting “%0%”.",
    safeDelete_loading: "Checking references…",
    safeDelete_error: "Unable to evaluate Safe Delete impact.",
    safeDelete_confirm: "Continue",
    safeDelete_visibleCount: "Visible references: %0%",
    safeDelete_restricted:
      "Additional references exist that you are not permitted to view. They still affect deletion policy.",
    safeDelete_decisionSafe: "Safe to delete — no indexed references.",
    safeDelete_decisionWarning: "Warning — referenced items were found.",
    safeDelete_decisionConfirm: "Confirmation required before deletion.",
    safeDelete_decisionBlocked: "Blocked — this item cannot be deleted while referenced.",
    safeDelete_decisionIndeterminate:
      "Cannot verify safety — the dependency index is unavailable or unhealthy.",
    safeDelete_dashboardHint:
      "Safe Delete guards trash and permanent delete using the dependency index.",
  },
};
