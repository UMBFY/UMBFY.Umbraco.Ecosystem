import { describe, expect, it } from "vitest";
import { hasInlineCredentials, parseTags, toNewsletterTarget } from "./marketing.api.js";

describe("newsletter target helpers", () => {
  it("reads stored values and defaults to double opt-in", () => {
    expect(toNewsletterTarget(null)).toEqual({
      connection: null,
      provider: null,
      apiKey: null,
      url: null,
      portalId: null,
      secret: null,
      doubleOptInTemplateId: null,
      listId: null,
      listName: null,
      doubleOptIn: true,
      tags: null,
    });
    expect(toNewsletterTarget("not json").connection).toBeNull();
    const value = toNewsletterTarget(
      JSON.stringify({
        provider: "mailchimp",
        apiKey: "k-us1",
        connection: "mailchimp",
        listId: "a1",
        doubleOptIn: false,
        tags: ["x", 3],
      }),
    );
    expect(value.provider).toBe("mailchimp");
    expect(value.apiKey).toBe("k-us1");
    expect(value.listId).toBe("a1");
    expect(value.doubleOptIn).toBe(false);
    expect(value.tags).toEqual(["x"]);
    expect(hasInlineCredentials(value)).toBe(true);
  });

  it("cleans tags", () => {
    expect(parseTags(" website , Spring,,website, " + "x".repeat(101))).toEqual(["website", "Spring"]);
    expect(parseTags(Array.from({ length: 12 }, (_, i) => `t${i}`).join(","))).toHaveLength(10);
  });
});
