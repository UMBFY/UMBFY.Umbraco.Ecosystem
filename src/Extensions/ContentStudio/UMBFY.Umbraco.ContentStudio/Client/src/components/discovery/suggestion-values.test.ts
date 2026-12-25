import { describe, expect, it } from "vitest";
import type { BusinessDiscoverySuggestionView } from "../../api/content-studio-business-discovery.api.js";
import { chosenFromStart, couldNotAdd, notFound, openSuggestions, readableValue, storedValue } from "./suggestion-values.js";

const suggestion = (part: Partial<BusinessDiscoverySuggestionView>): BusinessDiscoverySuggestionView => ({
  id: part.fieldPath ?? "id",
  fieldPath: "business.company.description",
  documentKind: "business",
  operationType: "set",
  currentValue: "",
  proposedValue: "We design offices.",
  sourceIds: [],
  itemIds: [],
  evidenceClass: "SourceSupported",
  reason: "",
  validationStatus: "valid",
  reviewStatus: "Pending",
  revision: 1,
  ...part,
});

describe("suggested values", () => {
  it("shows stored lists as lines a person can read", () => {
    expect(readableValue('[{"name":"Planning","description":"In 3D"},{"name":"Assembly","description":null}]')).toBe("Planning – In 3D\nAssembly");
    expect(readableValue('["Desks","Chairs"]')).toBe("Desks\nChairs");
    expect(readableValue('[{"text":"Founded in 1998"}]')).toBe("Founded in 1998");
    expect(readableValue('{"name":"Planning"}\nAssembly')).toBe("Planning\nAssembly");
  });

  it("leaves a normal text alone, also one that starts with a bracket", () => {
    expect(readableValue("[Northwind] designs offices")).toBe("[Northwind] designs offices");
    expect(readableValue(null)).toBe("");
  });

  it("writes a changed list back with its descriptions", () => {
    expect(storedValue("business.offerings.services", "Planning – In 3D\n\nAssembly")).toBe('{"name":"Planning","description":"In 3D"}\nAssembly');
    expect(storedValue("business.company.description", " Offices – and more ")).toBe("Offices – and more");
  });
});

describe("which suggestions are offered", () => {
  it("follows the order of the form and leaves out what is decided", () => {
    const groups = openSuggestions([
      suggestion({ fieldPath: "brand.voice.toneOfVoice" }),
      suggestion({ fieldPath: "business.company.description" }),
      suggestion({ fieldPath: "business.company.companyName" }),
      suggestion({ fieldPath: "business.company.mission", reviewStatus: "Applied" }),
    ]);
    expect(groups.map((g) => [g.step.id, g.suggestions.map((s) => s.fieldPath)])).toEqual([
      ["company", ["business.company.companyName", "business.company.description"]],
      ["tone", ["brand.voice.toneOfVoice"]],
    ]);
  });

  it("has nothing left when all are added or removed, and keeps what went wrong apart", () => {
    const decided = ["Applied", "Rejected", "Conflict", "Failed"].map((reviewStatus) => suggestion({ reviewStatus }));
    expect(openSuggestions(decided)).toEqual([]);
    expect(couldNotAdd(decided).map((s) => s.reviewStatus)).toEqual(["Conflict", "Failed"]);
  });

  it("names what AI did not find", () => {
    expect(notFound([suggestion({ proposedValue: "", evidenceClass: "MissingInformation" })])).toEqual(["business.company.description"]);
  });

  it("only ticks what stands on the website and replaces nothing", () => {
    expect(chosenFromStart(suggestion({}))).toBe(true);
    expect(chosenFromStart(suggestion({ evidenceClass: "Inferred", validationStatus: "needs-review" }))).toBe(false);
    expect(chosenFromStart(suggestion({ currentValue: "My own words" }))).toBe(false);
    expect(chosenFromStart(suggestion({ currentValue: '["Desks"]', operationType: "append" }))).toBe(true);
    expect(chosenFromStart(suggestion({ currentValue: "[]" }))).toBe(true);
  });
});
