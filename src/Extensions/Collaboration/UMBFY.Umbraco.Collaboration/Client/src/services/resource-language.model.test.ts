import { describe, expect, it } from "vitest";
import { isResourceCultureReady, languageOptionLabel, resourceCultureQuery, selectResourceCulture, workspaceCulture } from "./resource-language.model.js";

const langs = { isVariant: true, cultures: ["en-GB", "ar-SA"] };
const key = "d40c6c5f-b9e5-4925-b14f-59894828ee02";
describe("saved whole-item language scope", () => {
  it("defaults to the current saved variant and preserves canonical case", () => {
    expect(selectResourceCulture(langs, "ar-sa")).toBe("ar-SA");
    expect(selectResourceCulture(langs, "fr-FR")).toBeUndefined();
    expect(isResourceCultureReady(langs, "ar-SA")).toBe(true);
    expect(isResourceCultureReady(langs, "ar-sa")).toBe(false);
  });
  it("requires explicit choice when there are multiple languages and no route hint", () => {
    expect(selectResourceCulture(langs)).toBeUndefined();
    expect(selectResourceCulture({ isVariant: true, cultures: ["ar-SA"] })).toBe("ar-SA");
    expect(selectResourceCulture({ isVariant: true, cultures: [] })).toBeUndefined();
    expect(isResourceCultureReady(langs, null)).toBe(false);
    expect(isResourceCultureReady(undefined, null)).toBe(false);
  });
  it("does not scope invariant content or media", () => {
    const invariant = { isVariant: false, cultures: [] };
    expect(selectResourceCulture(invariant, "ar-SA")).toBe(null);
    expect(isResourceCultureReady(invariant, null)).toBe(true);
    expect(isResourceCultureReady(invariant, "ar-SA")).toBe(false);
    expect(resourceCultureQuery(null)).toBe("");
    expect(resourceCultureQuery("ar-SA")).toBe("resourceCulture=ar-SA");
  });
  it("reads a language only from the matching document editor route", () => {
    const route = "/umbraco/section/content/workspace/document/edit/" + key;
    expect(workspaceCulture(route + "/ar-SA/view/collaboration-discussions", "content", key)).toBe("ar-SA");
    expect(workspaceCulture(route + "/%ZZ/view/content", "content", key)).toBeUndefined();
    expect(workspaceCulture(route + "/invariant/view/content", "content", key)).toBeUndefined();
    expect(workspaceCulture(route + "/ar-SA/view/content", "media", key)).toBeUndefined();
    expect(workspaceCulture(route + "/ar-SA/view/content", "content", "other")).toBeUndefined();
    expect(languageOptionLabel("ar-SA")).toContain("ar-SA");
  });
});
