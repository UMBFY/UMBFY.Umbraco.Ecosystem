import { describe, expect, it } from "vitest";
import { parseTags, toNewsletterTarget } from "./marketing.api.js";

describe("newsletter target helpers", () => {
  it("reads stored values and defaults to double opt-in", () => {
    expect(toNewsletterTarget(null)).toEqual({ connection: null, listId: null, listName: null, doubleOptIn: true, tags: null });
    expect(toNewsletterTarget("not json").connection).toBeNull();
    const value = toNewsletterTarget(JSON.stringify({ connection: "news", listId: "a1", doubleOptIn: false, tags: ["x", 3] }));
    expect(value).toEqual({ connection: "news", listId: "a1", listName: null, doubleOptIn: false, tags: ["x"] });
  });

  it("cleans tags", () => {
    expect(parseTags(" website , Spring,,website, " + "x".repeat(101))).toEqual(["website", "Spring"]);
    expect(parseTags(Array.from({ length: 12 }, (_, i) => `t${i}`).join(","))).toHaveLength(10);
  });
});
