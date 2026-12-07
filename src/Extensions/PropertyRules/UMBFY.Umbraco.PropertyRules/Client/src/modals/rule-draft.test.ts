/** The editor's model conversions, which are where a rule can quietly lose data. */

import { describe, expect, it } from "vitest";

import {
  applyOperator,
  canSave,
  newCondition,
  newDraft,
  newTarget,
  preferredOperator,
  toDraft,
  toWriteModel,
  valueArity,
} from "./rule-draft.js";
import type { PropertyDefinitionModel, PropertyRuleResponseModel } from "../api/wire-types.js";

function property(overrides: Partial<PropertyDefinitionModel> = {}): PropertyDefinitionModel {
  return {
    key: "11111111-1111-4111-8111-111111111111",
    alias: "displayLink",
    name: "Display Link",
    editorAlias: "Umbraco.TrueFalse",
    sortOrder: 0,
    isMandatory: false,
    variesByCulture: false,
    isInherited: false,
    operators: ["isEmpty", "isNotEmpty", "isTrue", "isFalse", "equals", "notEquals"],
    ...overrides,
  };
}

describe("valueArity", () => {
  it("gives presence and boolean operators no comparison value", () => {
    for (const operator of ["isEmpty", "isNotEmpty", "isTrue", "isFalse"]) {
      expect(valueArity(operator), operator).toBe(0);
    }
  });

  it("gives between two bounds", () => {
    expect(valueArity("between")).toBe(2);
  });

  it("gives everything else one", () => {
    expect(valueArity("equals")).toBe(1);
    expect(valueArity("matchesRegex")).toBe(1);
  });
});

describe("preferredOperator", () => {
  it("starts a True/False property on isTrue, which is the common case", () => {
    expect(preferredOperator(property())).toBe("isTrue");
  });

  it("falls back to equality when the editor has no boolean comparison", () => {
    expect(preferredOperator(property({ operators: ["equals", "contains"] }))).toBe("equals");
  });

  it("never offers an operator the editor does not support", () => {
    const only = property({ operators: ["contains"] });
    expect(only.operators).toContain(preferredOperator(only));
  });
});

describe("applyOperator", () => {
  it("drops the comparison value when the new operator takes none", () => {
    const condition = { ...newCondition(property()), operator: "equals", values: ["yes"] };
    expect(applyOperator(condition, "isTrue").values).toEqual([]);
  });

  it("adds a second slot for between and keeps the first value", () => {
    const condition = { ...newCondition(property()), operator: "equals", values: ["5"] };
    expect(applyOperator(condition, "between").values).toEqual(["5", ""]);
  });
});

describe("defaults for a new target", () => {
  it("states both branches, so the rule is reversible", () => {
    const target = newTarget(property({ alias: "link" }));

    // A rule that only acted on match would leave the property hidden for good once the
    // condition turned false.
    expect(target.onMatch.visibility).toBe("show");
    expect(target.onMismatch.visibility).toBe("hide");
  });

  it("leaves validation and editability alone until the author asks", () => {
    const target = newTarget(property());

    expect(target.onMatch.validation).toBe("noChange");
    expect(target.onMatch.editability).toBe("noChange");
  });
});

describe("toWriteModel", () => {
  it("sends only the values the operator takes", () => {
    const draft = newDraft("cccccccc-cccc-4ccc-8ccc-cccccccccccc");
    draft.name = "Display Link";
    draft.conditions = [{ ...newCondition(property()), operator: "isTrue", values: ["leftover"] }];
    draft.targets = [newTarget(property({ key: "22222222-2222-4222-8222-222222222222", alias: "link" }))];

    const written = toWriteModel(draft) as {
      specification: { condition: { conditions: { values: string[] }[] } };
    };

    expect(written.specification.condition.conditions[0]!.values).toEqual([]);
  });

  it("sends a blank message as null rather than an empty string", () => {
    const draft = newDraft("cccccccc-cccc-4ccc-8ccc-cccccccccccc");
    draft.name = "Rule";
    draft.targets = [newTarget(property())];

    const written = toWriteModel(draft) as {
      specification: { targets: { onMatch: { validationMessage: string | null } }[] };
    };

    // An empty string would overwrite the localized default with nothing.
    expect(written.specification.targets[0]!.onMatch.validationMessage).toBeNull();
  });

  it("carries the version the edit started from", () => {
    const draft = { ...newDraft("c"), name: "Rule", version: 7, targets: [newTarget(property())] };
    expect((toWriteModel(draft) as { version: number }).version).toBe(7);
  });
});

describe("toDraft", () => {
  it("keeps nested conditions rather than losing the ones the editor has no row for", () => {
    const model = {
      id: "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa",
      contentTypeKey: "cccccccc-cccc-4ccc-8ccc-cccccccccccc",
      contentTypeAlias: "journeyCard",
      name: "Nested",
      enabled: true,
      priority: 10,
      schemaVersion: 1,
      createdUtc: "2026-01-01T00:00:00Z",
      updatedUtc: "2026-01-01T00:00:00Z",
      version: 3,
      conditionSummary: "",
      targetAliases: [],
      specification: {
        condition: {
          logic: "and",
          conditions: [{ propertyKey: "p1", propertyAlias: "a", operator: "isTrue", values: [] }],
          groups: [
            {
              logic: "or",
              conditions: [
                { propertyKey: "p2", propertyAlias: "b", operator: "isTrue", values: [] },
                { propertyKey: "p3", propertyAlias: "c", operator: "isTrue", values: [] },
              ],
            },
          ],
        },
        targets: [],
      },
    } satisfies PropertyRuleResponseModel;

    const draft = toDraft(model);

    expect(draft.conditions.map((condition) => condition.propertyAlias)).toEqual(["a", "b", "c"]);
  });
});

describe("canSave", () => {
  it("refuses a rule with no name", () => {
    const draft = { ...newDraft("c"), targets: [newTarget(property())] };
    expect(canSave(draft)).toBe(false);
  });

  it("refuses a rule that changes nothing because it has no target", () => {
    expect(canSave({ ...newDraft("c"), name: "Rule" })).toBe(false);
  });

  it("refuses a condition whose comparison value is still blank", () => {
    const draft = {
      ...newDraft("c"),
      name: "Rule",
      targets: [newTarget(property())],
      conditions: [{ ...newCondition(property()), operator: "equals", values: [""] }],
    };
    expect(canSave(draft)).toBe(false);
  });

  it("accepts a valueless operator with no comparison value", () => {
    const draft = {
      ...newDraft("c"),
      name: "Rule",
      targets: [newTarget(property())],
      conditions: [{ ...newCondition(property()), operator: "isTrue", values: [] }],
    };
    expect(canSave(draft)).toBe(true);
  });
});
