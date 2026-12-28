import { describe, expect, it } from "vitest";
import { choiceOptions, isKnownChoice } from "./choice.js";

describe("choice editor options", () => {
  it("parses value|label lists with commas or new lines", () => {
    expect(choiceOptions("16:9|Widescreen, 4:3|Classic\n1:1")).toEqual([
      { value: "16:9", label: "Widescreen" },
      { value: "4:3", label: "Classic" },
      { value: "1:1", label: "1:1" },
    ]);
  });

  it("drops empty and duplicate entries and accepts arrays", () => {
    expect(choiceOptions(["x|One", "x|Two", " ", "y"]).map((o) => o.value)).toEqual(["x", "y"]);
    expect(choiceOptions(undefined)).toEqual([]);
  });

  it("recognises older free-text values as custom", () => {
    const options = choiceOptions("linkedin|LinkedIn");
    expect(isKnownChoice(options, "linkedin")).toBe(true);
    expect(isKnownChoice(options, "LinkedIn ")).toBe(false);
    expect(isKnownChoice(options, undefined)).toBe(false);
  });
});
