import { describe, expect, it } from "vitest";
import type { ContentStudioPlan } from "../../api/content-studio-plan.api.js";
import { planNote } from "./plan-note.js";

const free: ContentStudioPlan = {
  state: "active",
  planName: "Free",
  features: ["content-studio.text", "content-studio.pages", "content-studio.translation"],
  pages: { limit: 7, used: 4, left: 3 },
  pagesUnknown: false,
  connections: 2,
};
const pro: ContentStudioPlan = {
  state: "active",
  planName: "Pro",
  features: [...free.features, "content-studio.pictures", "content-studio.brand-voice", "content-studio.routing"],
  pagesUnknown: false,
};

describe("planNote", () => {
  it("shows the numbers of the plan where pages are made", () => {
    for (const topic of ["pages", "translation", "all"] as const)
      expect(planNote(free, topic)).toEqual({ tone: "info", term: "contentStudio_planPagesLeft", values: ["Free", 3, 7] });
    expect(planNote(free, "connections")?.values).toEqual(["Free", 2]);
    expect(planNote({ ...free, pages: { limit: 7, used: 7, left: 0 } }, "pages")).toMatchObject({
      tone: "warning",
      term: "contentStudio_planPagesUsed",
    });
  });

  it("does not claim a number that could not be read", () => {
    expect(planNote({ ...free, pages: null, pagesUnknown: true }, "pages")?.term).toBe("contentStudio_planPagesUnknown");
  });

  it("says when something is not in the plan, and stays quiet otherwise", () => {
    for (const topic of ["pictures", "brand-voice", "routing"] as const) {
      expect(planNote(free, topic)?.term).toBe("contentStudio_planNotIncluded");
      expect(planNote(pro, topic)).toBeUndefined();
    }
    for (const topic of ["text", "pages", "connections"] as const) expect(planNote(pro, topic)).toBeUndefined();
    expect(planNote(free, "text")).toBeUndefined();
  });

  it("explains a site without a plan in every form, and leaves test sites alone", () => {
    const none: ContentStudioPlan = { state: "none", message: "Choose a plan.", features: [], pagesUnknown: false };
    expect(planNote(none, "text")).toEqual({ tone: "warning", text: "Choose a plan." });
    const development: ContentStudioPlan = { state: "development", features: [], pagesUnknown: false };
    expect(planNote(development, "pictures")).toBeUndefined();
    expect(planNote(development, "all")?.term).toBe("contentStudio_planDevelopment");
    expect(planNote(undefined, "all")).toBeUndefined();
  });
});
