import { describe, expect, it } from "vitest";
import en from "../../lang/en.js";
import { emptyBrandDocument, emptyBusinessDocument } from "../../api/content-studio-business-profiles.api.js";
import { checkProfile, isWebAddress, stepStatus } from "./business-profile-checks.js";
import { PROFILE_ESSENTIALS, PROFILE_STEPS, writeValue, type ProfileDocuments } from "./business-profile-steps.js";

const terms = en.contentStudio as Record<string, string>;
const empty = (): ProfileDocuments => ({ business: emptyBusinessDocument(), brand: emptyBrandDocument() });
const withAnswers = (answers: Record<string, unknown>) =>
  Object.entries(answers).reduce((documents, [path, value]) => writeValue(documents, path, value), empty());
const found = (answers: Record<string, unknown>, level: string) =>
  checkProfile(withAnswers(answers)).filter((p) => p.level === level).map((p) => p.text);
const step = (id: string) => PROFILE_STEPS.find((s) => s.id === id)!;

describe("the check of a business profile", () => {
  it("names every important answer that is missing, in words", () => {
    const missing = checkProfile(empty());
    expect(missing.map((p) => p.path)).toEqual(PROFILE_ESSENTIALS.map((e) => e.paths[0]));
    for (const problem of missing) expect(terms[problem.text], problem.text).toBeTruthy();
  });

  it("accepts either a product or a service", () => {
    expect(found({ "business.offerings.services": [{ name: "Cleaning" }] }, "missing")).not.toContain("bpWhyOfferMissing");
  });

  it.each(["hello@example.com", "first.last@sub.example.co.uk"])("accepts the email address %s", (email) => {
    expect(found({ "business.company.contact.email": email }, "error")).toEqual([]);
  });

  it.each(["hello", "hello@example", "a@b.com, c@d.com"])("refuses the email address %s", (email) => {
    expect(found({ "business.company.contact.email": email }, "error")).toEqual(["bpCheckEmail"]);
  });

  it("knows web addresses", () => {
    for (const good of ["https://www.example.com", "www.example.com", "example.com/about", "example.com:8080"]) expect(isWebAddress(good), good).toBe(true);
    for (const bad of ["example", "javascript:alert(1)", "mailto:a@b.com", "our site.com", "https://"]) expect(isWebAddress(bad), bad).toBe(false);
  });

  it("refuses a phone number with words", () => {
    expect(found({ "business.company.contact.phone": "+45 12 34 56 78" }, "error")).toEqual([]);
    expect(found({ "business.company.contact.phone": "call us" }, "error")).toEqual(["bpCheckPhone"]);
  });

  it("does not let a row without a name disappear", () => {
    expect(found({ "business.offerings.products": [{ name: "", description: "Baked every night" }] }, "error")).toEqual(["bpCheckRow"]);
    expect(found({ "business.claims.verifiedFacts": [{ text: " ", notes: "Register" }] }, "error")).toEqual(["bpCheckRow"]);
    expect(found({ "business.offerings.products": [{ name: "", description: "" }] }, "error")).toEqual([]);
  });

  it("finds answers that contradict each other", () => {
    expect(found({ "brand.voice.preferredTerminology": ["Cheap"], "brand.voice.restrictedTerminology": ["cheap"] }, "error")).toEqual(["bpCheckWords"]);
    expect(
      found({ "business.claims.approvedClaims": [{ text: "Free delivery" }], "business.claims.prohibitedClaims": [{ text: "free delivery" }] }, "error"),
    ).toEqual(["bpCheckClaims"]);
  });

  it("only advises about short or long answers", () => {
    expect(found({ "business.company.description": "We bake." }, "advice")).toEqual(["bpCheckShort"]);
    const examples = ["a", "b", "c", "d"];
    expect(found({ "brand.guidelines.exampleApprovedContent": examples }, "advice")).toEqual(["bpCheckRows"]);
  });

  it("says how far a step is", () => {
    const status = (id: string, answers: Record<string, unknown>) => {
      const documents = withAnswers(answers);
      return stepStatus(step(id), documents, checkProfile(documents));
    };
    expect(status("tone", {})).toBe("todo");
    expect(status("tone", { "brand.voice.toneOfVoice": "Calm" })).toBe("done");
    expect(status("facts", {})).toBe("optional");
    expect(status("company", { "business.company.contact.email": "x" })).toBe("problem");
  });

  it("has a text for every message", () => {
    for (const key of ["bpCheckRow", "bpCheckEmail", "bpCheckWebsite", "bpCheckPhone", "bpCheckShort", "bpCheckRows", "bpCheckWords", "bpCheckClaims"]) {
      expect(terms[key], key).toBeTruthy();
    }
  });
});
