import { describe, expect, it } from "vitest";
import { blockFromFieldAnchor, discussionTargetLabel, discussionScopeLabel, discussionWorkspaceVariant, fieldLink, fieldQuery, matchesFieldAnchor, statusLabel, type PropertyTarget } from "./property-discussion.model.js";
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

  it("labels and navigates a block without treating it as a whole-field discussion", () => {
    const block = { ...target, blockKey: "f77db45c-5402-4bc4-b8dc-7d517d634254", blockName: "Block 2 · Text" };
    expect(discussionTargetLabel(block)).toBe("Summary / Block 2 · Text");
    expect(discussionScopeLabel(block)).toBe("Block · Language: en-GB");
    expect(discussionScopeLabel({ ...block, culture: null })).toBe("Shared block");
    const hash = new URLSearchParams(fieldLink("content", key, block)!.split("#")[1]);
    expect(blockFromFieldAnchor(hash, key, "summary", "en-GB", null)).toBe(block.blockKey);
    expect(blockFromFieldAnchor(hash, key, "summary", "ar-SA", null)).toBeUndefined();
    expect(blockFromFieldAnchor(hash, key, "title", "en-GB", null)).toBeUndefined();
    expect(fieldLink("content", key, { ...block, orphaned: true })).toBeUndefined();
    expect(fieldQuery({ resourceKind: "content", resourceKey: key, resourceName: "Page", alias: "summary",
      culture: "en-GB", blockKey: block.blockKey }).get("blockKey")).toBe(block.blockKey);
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

describe("discussion scope and variant targeting", () => {
  it("distinguishes item-wide, shared and language-specific feedback", () => {
    expect(discussionScopeLabel()).toBe("Entire item");
    expect(discussionScopeLabel(null)).toBe("Entire item");
    expect(discussionScopeLabel(null, "ar-SA")).toBe("Language: ar-SA");
    expect(discussionScopeLabel({ ...target, culture: null, navigationCulture: "en-GB" })).toBe("Shared field");
    expect(discussionScopeLabel(target)).toBe("Language: en-GB");
    expect(discussionScopeLabel({ ...target, culture: "ar-SA", orphaned: true })).toBe("Language: ar-SA");
  });

  it("uses the persisted field language rather than an inconsistent navigation hint", () => {
    const arabic = { ...target, culture: "ar-SA", navigationCulture: "en-GB" };
    const href = fieldLink("content", key, arabic);
    expect(href).toContain("/ar-SA/view/content/");
    expect(href).toContain("culture=ar-SA");
    expect(discussionWorkspaceVariant("content", { ...arabic, culture: null })).toBe("en-GB");
    expect(discussionWorkspaceVariant("media", arabic)).toBe("invariant");
    expect(discussionWorkspaceVariant("content", null)).toBe("invariant");
    expect(discussionWorkspaceVariant("content", null, "ar-SA")).toBe("ar-SA");
  });

  it("focuses only the exact saved property and unsegmented variant", () => {
    const hash = new URLSearchParams({ resource: key, collaborationField: "summary", culture: "ar-SA" });
    expect(matchesFieldAnchor(hash, key, "summary", "ar-SA", null)).toBe(true);
    expect(matchesFieldAnchor(hash, key, "summary", "ar-sa", null)).toBe(true);
    expect(matchesFieldAnchor(hash, key.toUpperCase(), "summary", "ar-SA", null)).toBe(true);
    expect(matchesFieldAnchor(hash, key, "summary", "en-GB", null)).toBe(false);
    expect(matchesFieldAnchor(hash, key, "summary", null, null)).toBe(false);
    expect(matchesFieldAnchor(hash, key, "summary", "ar-SA", "segment")).toBe(false);
    expect(matchesFieldAnchor(hash, key, "title", "ar-SA", null)).toBe(false);
    expect(matchesFieldAnchor(hash, "other-resource", "summary", "ar-SA", null)).toBe(false);
    hash.delete("culture");
    expect(matchesFieldAnchor(hash, key, "summary", null, null)).toBe(false);
    hash.set("culture", "");
    expect(matchesFieldAnchor(hash, key, "summary", null, null)).toBe(true);
  });
});
