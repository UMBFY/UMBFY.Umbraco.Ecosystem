import { describe, expect, it } from "vitest";
import { buildContentHealthQueryParams } from "./content-health.api.js";

describe("content-health.api helpers", () => {
  it("builds paging and filter query params", () => {
    const params = buildContentHealthQueryParams({
      skip: 25,
      take: 50,
      findingCode: "MissingTarget",
      sourceKind: "content",
      culture: "en",
    });
    expect(params.get("skip")).toBe("25");
    expect(params.get("take")).toBe("50");
    expect(params.get("findingCode")).toBe("MissingTarget");
    expect(params.get("sourceKind")).toBe("content");
    expect(params.get("culture")).toBe("en");
  });
});
