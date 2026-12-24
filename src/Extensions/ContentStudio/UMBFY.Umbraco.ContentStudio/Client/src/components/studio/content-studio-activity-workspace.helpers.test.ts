import { describe, expect, it } from "vitest";
import {
  jobTypeTerm,
  activityIsPartiallyAvailable,
  activitySectionFromError,
  activitySectionFromItems,
} from "./content-studio-activity-workspace.helpers.js";

describe("activity section status helpers", () => {
  it("maps request errors without collapsing to empty", () => {
    expect(activitySectionFromError("unauthorized")).toEqual({ kind: "unauthorized" });
    expect(activitySectionFromError("forbidden")).toEqual({ kind: "forbidden" });
    expect(activitySectionFromError("failed")).toEqual({ kind: "failed" });
  });

  it("distinguishes empty from ready", () => {
    expect(activitySectionFromItems(0)).toEqual({ kind: "empty" });
    expect(activitySectionFromItems(2)).toEqual({ kind: "ready" });
  });

  it("detects partial availability across sections", () => {
    expect(
      activityIsPartiallyAvailable({ kind: "ready" }, { kind: "failed" }, { kind: "empty" }),
    ).toBe(true);
    expect(
      activityIsPartiallyAvailable({ kind: "unauthorized" }, { kind: "failed" }, { kind: "forbidden" }),
    ).toBe(false);
    expect(
      activityIsPartiallyAvailable({ kind: "ready" }, { kind: "empty" }, { kind: "ready" }),
    ).toBe(false);
  });
});

describe("jobTypeTerm", () => {
  it("says what each job made", () => {
    expect(jobTypeTerm("page-plan")).toBe("contentStudio_proposalKindPagePlan");
    expect(jobTypeTerm("business-discovery")).toBe("contentStudio_proposalsKindDiscovery");
    expect(jobTypeTerm("generate-fields")).toBe("contentStudio_proposalKindText");
  });
});
