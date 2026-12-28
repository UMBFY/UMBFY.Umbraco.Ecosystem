import { describe, expect, it } from "vitest";
import en from "../../lang/en.js";
import { emptyBrandDocument, emptyBusinessDocument } from "../../api/content-studio-business-profiles.api.js";
import {
  addWords,
  changedDocuments,
  essentialsState,
  filledCount,
  LANGUAGE_FIELDS,
  languageDocuments,
  normaliseColour,
  ownLanguageFields,
  PROFILE_ESSENTIALS,
  PROFILE_STEPS,
  readValue,
  startingDocuments,
  stepFields,
  tidyDocuments,
  writeValue,
} from "./business-profile-steps.js";

const terms = en.contentStudio as Record<string, string>;
const fields = PROFILE_STEPS.flatMap(stepFields);
const empty = () => ({ business: emptyBusinessDocument(), brand: emptyBrandDocument() });

describe("the business profile form", () => {
  it("explains every field, and shows an example wherever something is typed", () => {
    for (const field of fields) {
      expect(terms[field.label], field.path).toBeTruthy();
      expect(terms[field.help], field.path).toBeTruthy();
      if (field.kind !== "colours" && field.kind !== "logos") expect(terms[field.example ?? ""], field.path).toBeTruthy();
      if (field.kind === "named" || field.kind === "claims") {
        expect(terms[field.detail ?? ""], field.path).toBeTruthy();
        expect(terms[field.detailExample ?? ""], field.path).toBeTruthy();
      }
    }
  });

  it("shows longer examples wherever AI uses the answer, except for names", () => {
    const without = fields.filter((f) => !f.examples).map((f) => f.path);
    expect(without.filter((path) => !/contact|legalName|companyName|industry$|brandName|countries|Colors|logo/.test(path))).toEqual([]);
    for (const { examples } of fields) {
      for (const example of examples ? terms[examples].split("|") : []) expect(example).toMatch(/^[A-Z][\w ]+: \S/);
    }
  });

  it("shows for every step what AI writes without and with it", () => {
    for (const step of PROFILE_STEPS) for (const key of [step.without, step.with, `${step.title}About`]) expect(terms[key], key).toBeTruthy();
  });

  it("gives every field of the stored documents a place, and only once", () => {
    const leaves = (value: unknown, path: string): string[] =>
      value && typeof value === "object" && !Array.isArray(value)
        ? Object.entries(value).flatMap(([key, inner]) => leaves(inner, `${path}.${key}`))
        : [path];
    const stored = [...leaves(empty().business, "business"), ...leaves(empty().brand, "brand")];
    const paths = fields.map((f) => f.path);
    expect(new Set(paths).size).toBe(paths.length);
    expect(stored.filter((path) => !paths.includes(path) && !path.endsWith(".schemaVersion"))).toEqual([]);
  });

  it("points every important answer to a field that exists", () => {
    for (const essential of PROFILE_ESSENTIALS) {
      const step = PROFILE_STEPS.find((s) => s.id === essential.step)!;
      for (const path of essential.paths) expect(stepFields(step).map((f) => f.path)).toContain(path);
    }
    expect(LANGUAGE_FIELDS.every(Boolean)).toBe(true);
  });
});

describe("answers", () => {
  it("changes one value and leaves the original alone", () => {
    const before = empty();
    const after = writeValue(before, "business.company.contact.email", "hello@example.com");
    expect(readValue(after, "business.company.contact.email")).toBe("hello@example.com");
    expect(readValue(before, "business.company.contact.email")).toBeFalsy();
  });

  it("does not see an empty row as a change, and never stores it", () => {
    const saved = empty();
    const draft = writeValue(saved, "business.offerings.products", [{ name: " Desks ", description: "" }, { name: "  ", description: "" }]);
    expect(changedDocuments(saved, writeValue(saved, "business.offerings.products", [{ name: "", description: "" }])).size).toBe(0);
    expect([...changedDocuments(saved, draft)]).toEqual(["business"]);
    expect(tidyDocuments(draft).business.offerings.products).toEqual([{ name: "Desks", description: null }]);
  });

  it("knows which half changed", () => {
    const saved = empty();
    expect([...changedDocuments(saved, writeValue(saved, "brand.voice.toneOfVoice", "Calm"))]).toEqual(["brand"]);
  });

  it("starts with the name, so nobody types it twice", () => {
    const documents = startingDocuments("Northwind");
    const done = essentialsState(documents).filter((e) => e.done).map((e) => e.essential.id);
    expect(done).toEqual(["name", "brand"]);
    expect(filledCount(documents, PROFILE_STEPS[0]).filled).toBe(1);
  });

  it("adds several words at once, without doubles", () => {
    expect(addWords(["Desks"], "chairs, desks; lamps\n")).toEqual(["Desks", "chairs", "lamps"]);
  });

  it("understands short colour codes and refuses other text", () => {
    expect(normaliseColour("0A5")).toBe("#00aa55");
    expect(normaliseColour("#1B264F")).toBe("#1b264f");
    expect(normaliseColour("blue")).toBeUndefined();
  });
});

describe("texts per language", () => {
  const version = {
    business: writeValue(emptyBusinessDocument(), "company.industry", "Indretning"),
    brand: null,
  };

  it("keeps texts that this form does not show first", () => {
    const next = languageDocuments(version, { "brand.identity.tagline": "Kontorer folk kan lide" })!;
    expect(ownLanguageFields(next).map((f) => f.path)).toEqual(["business.company.industry", "brand.identity.tagline"]);
  });

  it("follows the profile again when the last text is emptied", () => {
    expect(languageDocuments(version, { "business.company.industry": "  " })).toBeUndefined();
  });
});
