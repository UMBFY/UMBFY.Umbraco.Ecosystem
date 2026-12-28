import { describe, expect, it } from "vitest";
import { findSources, leaveOut, rememberSources } from "./knowledge-sources.js";

const home = { id: "1", name: "Home", culture: "" };
const about = { id: "2", name: "About our shop", culture: "en-US" };
const nameless = { id: "3", name: null, culture: "" };

describe("knowledge sources", () => {
  it("keeps a source that was left out, so it can be chosen again", () => {
    expect(rememberSources([home, about], [home])).toEqual([about, home]);
    expect(rememberSources([nameless], [home]).map((s) => s.id)).toEqual(["1", "3"]);
  });

  it("finds a page by any of its words", () => {
    expect(findSources([home, about, nameless], "SHOP about")).toEqual([about]);
    expect(findSources([home, about, nameless], " ")).toHaveLength(3);
  });

  it("leaves sources out and takes them back", () => {
    expect(leaveOut(["1"], ["1", "2"], false)).toEqual(["1", "2"]);
    expect(leaveOut(["1", "2"], ["2"], true)).toEqual(["1"]);
  });
});
