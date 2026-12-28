import { describe, expect, it } from "vitest";
import { isStagePassed, resolveActiveStage, STAGE_ORDER } from "./sync-stage.js";

describe("sync stage", () => {
  it("follows the work when the operator has not asked for anything", () => {
    expect(resolveActiveStage("review", "")).toBe("review");
    expect(resolveActiveStage("select", "")).toBe("select");
  });

  it("goes back to a stage already reached", () => {
    // The whole point of showing one stage at a time: re-reading the differences behind a plan
    // before approving it has to be possible.
    expect(resolveActiveStage("review", "compare")).toBe("compare");
    expect(resolveActiveStage("deploy", "select")).toBe("select");
  });

  it("ignores a request to skip ahead of the work", () => {
    // There is no plan to review before one is built, and an empty Review stage reads as a bug.
    expect(resolveActiveStage("compare", "deploy")).toBe("compare");
    expect(resolveActiveStage("select", "review")).toBe("select");
  });

  it("stays put when the requested stage is the one already showing", () => {
    expect(resolveActiveStage("compare", "compare")).toBe("compare");
  });

  it("treats only earlier stages as passed", () => {
    expect(isStagePassed("select", "review")).toBe(true);
    expect(isStagePassed("compare", "review")).toBe(true);
    expect(isStagePassed("review", "review")).toBe(false);
    expect(isStagePassed("deploy", "review")).toBe(false);
  });

  it("orders the stages the way the work happens", () => {
    // Compare before review before deploy: the order is what every other rule here is read against.
    expect(STAGE_ORDER).toEqual(["select", "compare", "review", "deploy"]);
  });
});
