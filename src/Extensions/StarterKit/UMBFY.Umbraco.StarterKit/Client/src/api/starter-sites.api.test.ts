import { describe, expect, it } from "vitest";
import { splitList } from "./starter-sites.api.js";

describe("splitList", () => {
  it("splits domains on commas, spaces, semicolons and new lines", () => {
    expect(splitList("example.com, www.example.com;staging.example.com\nfoo.test")).toEqual([
      "example.com",
      "www.example.com",
      "staging.example.com",
      "foo.test",
    ]);
  });

  it("returns an empty list for blank input", () => {
    expect(splitList("   ")).toEqual([]);
  });
});
