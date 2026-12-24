import type { ContentStudioPlan, PlanFeature } from "../../api/content-studio-plan.api.js";

/** What a form needs to know about the plan. "connections" is about the number of AI connections. */
export type PlanTopic = PlanFeature | "connections" | "all";

export interface PlanNote {
  tone: "info" | "warning";
  /** A text from the server, or a term with its values. */
  text?: string;
  term?: string;
  values?: (string | number)[];
}

/** One sentence about the plan for this form, or nothing when there is nothing to know. */
export function planNote(plan: ContentStudioPlan | undefined, topic: PlanTopic): PlanNote | undefined {
  if (!plan) return undefined;
  const name = plan.planName || "";
  const note = (tone: PlanNote["tone"], term: string, ...values: (string | number)[]): PlanNote => ({ tone, term, values });

  if (plan.state === "development") return topic === "all" ? note("info", "contentStudio_planDevelopment") : undefined;
  if (plan.state === "none") return { tone: "warning", text: plan.message ?? undefined };

  if (topic === "connections")
    return plan.connections == null ? undefined : note("info", "contentStudio_planConnections", name, plan.connections);
  if (topic !== "all" && !plan.features.includes(`content-studio.${topic}`))
    return note("warning", "contentStudio_planNotIncluded", name);
  if (topic === "pages" || topic === "translation" || topic === "all") {
    if (plan.pagesUnknown) return note("warning", "contentStudio_planPagesUnknown");
    if (plan.pages)
      return plan.pages.left > 0
        ? note("info", "contentStudio_planPagesLeft", name, plan.pages.left, plan.pages.limit)
        : note("warning", "contentStudio_planPagesUsed", name, plan.pages.limit);
  }
  return topic === "all" ? note("info", "contentStudio_planActive", name) : undefined;
}
