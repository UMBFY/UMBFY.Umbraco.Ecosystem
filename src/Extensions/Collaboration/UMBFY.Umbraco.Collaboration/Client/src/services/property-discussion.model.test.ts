import { describe, expect, it } from "vitest";
import { fieldLink, fieldQuery, statusLabel, type PropertyTarget } from "./property-discussion.model.js";
import { inboxEventLabel } from "./discussion-inbox.model.js";

const key = "d40c6c5f-b9e5-4925-b14f-59894828ee02";
const target: PropertyTarget = {
  propertyKey: key, propertyName: "Summary", propertyAlias: "summary", culture: "en-GB",
  navigationCulture: "en-GB", tabName: "Main Content", orphaned: false,
};
describe("property discussion navigation", () => {
  it("uses the authorized current property alias, culture and native tab", () => {
    const link = fieldLink("content", key, target);
    expect(link).toContain("/en-GB/view/content/tab/main-content#");
    expect(link).toContain("collaborationField=summary");
    expect(link).toContain("resource=" + key);
  });

  it("does not retarget orphaned or invalid fields", () => {
    expect(fieldLink("content", key, { ...target, orphaned: true })).toBeUndefined();
    expect(fieldLink("media", "bad", target)).toBeUndefined();
  });

  it("uses invariant property identity independent of workspace language", () => {
    expect(fieldQuery({ resourceKind: "content", resourceKey: key, resourceName: "Page", alias: "summary", culture: null }).toString()).toBe("propertyAlias=summary");
    expect(fieldLink("content", key, { ...target, culture: null })).toContain("/en-GB/");
    expect(statusLabel("awaiting-review")).toBe("Awaiting review");
    expect(inboxEventLabel("assignment")).toBe("Content change requested");
  });
});
