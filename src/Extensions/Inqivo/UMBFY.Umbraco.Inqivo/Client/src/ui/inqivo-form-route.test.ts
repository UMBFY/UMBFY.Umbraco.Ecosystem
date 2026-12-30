import { describe, expect, it } from "vitest";
import { formHref, formLocation, formsBasePath } from "./inqivo-form-route.js";
const root = "11111111-1111-4111-8111-111111111111";
const form = "22222222-2222-4222-8222-222222222222";
describe("form workspace addresses", () => {
  it.each(["/umbraco/section/umbfy/inqivo", "/umbraco/section/inqivo"])("keeps the selected form under Forms (%s)", prefix => {
    const base = prefix + "/view/forms";
    const href = formHref(base, root, form);
    expect(formsBasePath(href)).toBe(base);
    expect(formsBasePath(prefix + "/view/submissions")).toBe(base);
    expect(formLocation(href)).toEqual({ root, formId: form });
    expect(formLocation(base)).toBeUndefined();
  });
  it("rejects malformed and unexpected route selectors", () => {
    expect(formLocation("/view/forms/not-a-guid/" + form)).toBeUndefined();
    expect(formLocation("/view/forms/" + root + "/" + form + "/nested")).toBeUndefined();
    expect(() => formHref("/view/forms", root, "../" + form)).toThrow();
  });
});
