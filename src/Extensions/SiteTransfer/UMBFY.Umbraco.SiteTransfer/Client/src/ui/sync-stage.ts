/** Stages of the compare → plan → review → deploy workflow. */
export type SyncStage = "select" | "compare" | "review" | "deploy";

export const STAGE_ORDER: readonly SyncStage[] = ["select", "compare", "review", "deploy"] as const;

/**
 * Which stage to show, given how far the work has got and where the operator asked to look.
 *
 * The workflow used to render every stage at once — selectors, counts, differences, the plan,
 * approval and execution in one column — so "what do I do now?" had no answer on screen. Showing
 * one stage at a time only works if going back is possible: a plan is built from a comparison, and
 * re-reading the differences behind it is the obvious thing to want before approving.
 *
 * A request to look further ahead than the work has reached is ignored rather than honoured. There
 * is no plan to review before one is built, and an empty Review stage would read as a bug.
 */
export function resolveActiveStage(reached: SyncStage, requested: SyncStage | ""): SyncStage {
  if (!requested) {
    return reached;
  }
  return STAGE_ORDER.indexOf(requested) <= STAGE_ORDER.indexOf(reached) ? requested : reached;
}

/** Whether `stage` is behind `active`, and so can be returned to. */
export function isStagePassed(stage: SyncStage, active: SyncStage): boolean {
  return STAGE_ORDER.indexOf(stage) < STAGE_ORDER.indexOf(active);
}
