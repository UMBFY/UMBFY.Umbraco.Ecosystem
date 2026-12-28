import { CONTENT_STUDIO_PLAN_PATH } from "../constants.js";
import { contentStudioGet, type ContentStudioAuthConfig } from "./content-studio-http.js";

export type PlanFeature = "text" | "pages" | "translation" | "pictures" | "brand-voice" | "routing";

export interface ContentStudioPlan {
  /** "development" is a local test site: everything works and nothing is counted. "none" is a site without a plan. */
  state: "development" | "active" | "none";
  planName?: string | null;
  /** Why nothing can be started. */
  message?: string | null;
  features: string[];
  /** Missing when the plan does not limit new and translated pages. */
  pages?: { limit: number; used: number; left: number } | null;
  /** The plan limits pages, but UMBFY could not be asked how many are left. */
  pagesUnknown: boolean;
  /** Missing when any number of AI connections can be used. */
  connections?: number | null;
  manageUrl?: string | null;
}

export function fetchContentStudioPlan(
  auth: () => Promise<ContentStudioAuthConfig>,
  fetchImpl?: typeof fetch,
): Promise<ContentStudioPlan> {
  return contentStudioGet<ContentStudioPlan>(CONTENT_STUDIO_PLAN_PATH, auth, undefined, fetchImpl);
}
