import { describe, expect, it } from "vitest";
import { semanticRoleLabel, semanticRoleTermKey } from "./semantic-role-labels.js";

describe("semanticRoleLabel", () => {
  it("maps known roles to localization keys", () => {
    expect(semanticRoleTermKey("seoTitle")).toBe("contentStudio_roleSeoTitle");
    expect(semanticRoleTermKey("robots")).toBe("contentStudio_roleRobots");
    expect(semanticRoleTermKey("unknownRole")).toBeUndefined();
  });

  it("localizes known roles and falls back to the raw id", () => {
    const localize = (key: string) => (key === "contentStudio_rolePageHeading" ? "Page heading" : key);
    expect(semanticRoleLabel(localize, "pageHeading")).toBe("Page heading");
    expect(semanticRoleLabel(localize, "customRole")).toBe("customRole");
  });
});
