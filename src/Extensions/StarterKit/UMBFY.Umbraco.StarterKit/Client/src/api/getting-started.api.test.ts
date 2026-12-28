import { describe, expect, it } from "vitest";
import {
  HELP_TOPICS,
  nextStep,
  progressLabel,
  progressPercent,
  stepHref,
  type GettingStartedStep,
  type GettingStartedWebsite,
} from "./getting-started.api.js";

const step = (id: string, done: boolean, optional = false, targetKey: string | null = "k-" + id): GettingStartedStep => ({
  id,
  title: id,
  description: "",
  done,
  optional,
  actionLabel: "Open",
  target: "document",
  targetKey,
});

const site = (steps: GettingStartedStep[]): GettingStartedWebsite => {
  const required = steps.filter((s) => !s.optional);
  const completed = required.filter((s) => s.done).length;
  return { homeKey: "h", name: "Acme", steps, required: required.length, completed, isComplete: completed === required.length };
};

describe("getting started", () => {
  it("links document steps to their editor and the create step to Starter Sites", () => {
    expect(stepHref(step("branding", false))).toBe("section/content/workspace/document/edit/k-branding");
    expect(stepHref({ ...step("create", false, false, null), target: "starter-sites" })).toBe("section/content/dashboard/starter-sites");
    expect(stepHref(step("x", false, false, null))).toBeUndefined();
  });

  it("works on the first required step before optional ones", () => {
    const s = site([step("a", true), step("domain", false, true), step("b", false), step("c", false)]);
    expect(nextStep(s)?.id).toBe("b");
    expect(nextStep(site([step("a", true), step("domain", false, true)]))?.id).toBe("domain");
    expect(nextStep(site([step("a", true)]))).toBeUndefined();
  });

  it("reports progress over the required steps only", () => {
    const s = site([step("a", true), step("b", false), step("domain", false, true)]);
    expect(progressPercent(s)).toBe(50);
    expect(progressLabel(s)).toBe("1 of 2 steps done");
    const done = site([step("a", true), step("domain", false, true)]);
    expect(progressPercent(done)).toBe(100);
    expect(progressLabel(done)).toContain("Ready");
  });

  it("explains the theme's own tabs, the named styles and the spacing step", () => {
    const byId = new Map(HELP_TOPICS.map((t) => [t.id, t]));
    const look = byId.get("look");
    expect(look).toBeDefined();
    for (const tab of ["General", "Colours", "Fonts", "Spaces", "Buttons", "Sections", "Effects", "Advanced"]) {
      expect(look!.points.join(" ")).toContain(tab);
    }

    const styles = byId.get("styles");
    expect(styles).toBeDefined();
    expect(styles!.points.join(" ")).toContain("Base Content Section");
    expect(styles!.points.join(" ")).toContain("Base Button");

    const spacing = byId.get("spacing");
    expect(spacing).toBeDefined();
    expect(spacing!.points.join(" ")).toContain("None is a decision");
  });

  it("has unique, non-empty help topics", () => {
    expect(new Set(HELP_TOPICS.map((t) => t.id)).size).toBe(HELP_TOPICS.length);
    for (const topic of HELP_TOPICS) {
      expect(topic.title.length).toBeGreaterThan(0);
      expect(topic.points.length).toBeGreaterThan(0);
      expect(topic.points.join(" ")).not.toMatch(/https?:\/\//);
    }
  });
});
