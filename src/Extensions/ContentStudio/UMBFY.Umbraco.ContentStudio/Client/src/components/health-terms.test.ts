import { describe, expect, it } from "vitest";
import en from "../lang/en.js";
import { RULES, ruleValues, scoreLevel, unknownRules } from "./health-terms.js";

describe("health in plain language", () => {
  it("has a name, a problem, a reason and a next step for every rule", () => {
    const terms = Object.keys(en.contentStudio);
    for (const rule of Object.values(RULES))
      for (const part of ["Name", "Problem", "Why", "Fix"]) expect(terms).toContain(`healthRule${rule.term}${part}`);
  });

  it("judges a score", () => {
    expect([100, 80, 79.4, 50, 49, null].map(scoreLevel)).toEqual(["good", "good", "fair", "fair", "poor", "none"]);
  });

  it("reads the number a rule measured", () => {
    expect(ruleValues("chars=72")).toEqual(["72"]);
    expect(ruleValues("automatic")).toEqual([]);
    expect(ruleValues(null)).toEqual([]);
  });

  it("leaves a rule it does not know to the text of the server", () => {
    expect(unknownRules(["seo.title-present", "seo.new-rule"])).toEqual(["seo.new-rule"]);
  });
});
