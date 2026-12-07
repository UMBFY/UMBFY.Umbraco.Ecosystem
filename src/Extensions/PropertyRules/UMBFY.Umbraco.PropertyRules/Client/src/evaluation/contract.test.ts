/**
 * The TypeScript half of the client/server contract. Every case in the shared fixtures
 * runs here and in the xUnit suite; a case that passes in one and not the other fails CI
 * (ADR-0019 D6).
 */

import { describe, expect, it } from "vitest";

import { caseName, keyForAlias, loadCases, requiredString, ruleIdForFixture, stringArray } from "./fixtures.test-support.js";
import { isValueEmptyForEditor } from "./emptiness.js";
import { asText, normalizeValue, type NormalizedValue } from "./normalize.js";
import { evaluateOperator } from "./operators.js";
import { lookupFrom, resolveRules } from "./resolve.js";
import {
  isConditionOperator,
  type ConditionLogic,
  type EditabilityAction,
  type PropertyActionSet,
  type PropertyReference,
  type PropertyRule,
  type ResolvedPropertyState,
  type RuleCondition,
  type RuleConditionGroup,
  type RuleTarget,
  type ValidationAction,
  type VisibilityAction,
} from "./types.js";

describe("normalization fixtures", () => {
  for (const node of loadCases("normalization.json")) {
    it(caseName(node), () => {
      const actual = normalizeValue(node["raw"]);
      const expected = node["expect"] as Record<string, unknown>;
      const kind = expected["kind"] as string;

      expect(actual.kind).toBe(kind);

      switch (kind) {
        case "boolean":
          expect(actual.boolean).toBe(expected["boolean"]);
          break;

        case "number":
          // Held as a string in the fixture so neither side loses precision on the way in.
          expect(actual.number).toBe(Number(expected["number"] as string));
          break;

        case "date":
          expect(actual.date).toBe(Date.parse(expected["date"] as string));
          break;

        case "text":
          expect(actual.text).toBe(expected["text"]);
          break;

        case "collection":
          expect(actual.items).toEqual(expected["items"]);
          break;

        case "empty":
          expect(actual.kind).toBe("empty");
          break;

        default:
          throw new Error(`Fixture uses unknown kind '${kind}'.`);
      }
    });
  }
});

describe("operator fixtures", () => {
  for (const node of loadCases("operators.json")) {
    it(caseName(node), () => {
      const operator = requiredString(node, "operator");
      expect(
        isConditionOperator(operator),
        `Fixture names operator '${operator}', which the registry does not know.`,
      ).toBe(true);

      const value: NormalizedValue = normalizeValue(node["raw"]);
      const actual = evaluateOperator(
        operator as Parameters<typeof evaluateOperator>[0],
        value,
        stringArray(node, "values"),
      );

      expect(actual).toBe(node["expect"]);
    });
  }
});

describe("resolution fixtures", () => {
  for (const node of loadCases("resolution.json")) {
    it(caseName(node), () => {
      const values = new Map<string, unknown>();
      const properties = (node["properties"] ?? {}) as Record<string, unknown>;
      for (const [alias, raw] of Object.entries(properties)) {
        values.set(keyForAlias(alias), raw);
      }

      const rules = ((node["rules"] ?? []) as Record<string, unknown>[]).map(buildRule);
      const states = resolveRules(rules, lookupFrom(values));

      const expected = (node["expect"] ?? {}) as Record<string, Record<string, unknown>>;

      // An empty "expect" asserts that nothing was touched at all, which is how the
      // fixtures pin down that a no-op target produces no guard.
      expect(states.size).toBe(Object.keys(expected).length);

      for (const [alias, want] of Object.entries(expected)) {
        const state = states.get(keyForAlias(alias));
        expect(state, `No resolved state for '${alias}'.`).toBeDefined();

        for (const axis of [
          "hidden",
          "required",
          "writeDenied",
          "readOnly",
          "hiddenAndRequiredConflict",
        ] as const satisfies readonly (keyof ResolvedPropertyState)[]) {
          if (axis in want) {
            expect(state![axis], `${alias}.${axis}`).toBe(want[axis]);
          }
        }

        if ("validationMessage" in want) {
          expect(state!.validationMessage).toBe(want["validationMessage"] ?? null);
        }
      }
    });
  }
});

function buildRule(node: Record<string, unknown>, index: number): PropertyRule {
  const name = typeof node["name"] === "string" ? node["name"] : `rule-${index}`;

  return {
    // A deterministic id per position, so the priority tie-break is stable and matches
    // the order the C# suite produces.
    id: ruleIdForFixture(index, name),
    contentTypeKey: keyForAlias("fixtureContentType"),
    name,
    enabled: node["enabled"] === undefined ? true : node["enabled"] === true,
    priority: typeof node["priority"] === "number" ? node["priority"] : 0,
    condition: buildGroup(node["condition"]),
    targets: ((node["targets"] ?? []) as Record<string, unknown>[]).map(buildTarget),
  };
}

function buildGroup(raw: unknown): RuleConditionGroup {
  if (raw === null || raw === undefined) {
    return { logic: "and" };
  }

  const node = raw as Record<string, unknown>;
  const logic: ConditionLogic =
    node["logic"] === "or" ? "or" : node["logic"] === "not" ? "not" : "and";

  return {
    logic,
    conditions: ((node["conditions"] ?? []) as Record<string, unknown>[]).map(buildCondition),
    groups: ((node["groups"] ?? []) as unknown[]).map(buildGroup),
  };
}

function buildCondition(node: Record<string, unknown>): RuleCondition {
  return {
    source: reference(requiredString(node, "propertyAlias")),
    operator: requiredString(node, "operator"),
    values: stringArray(node, "values"),
  };
}

function buildTarget(node: Record<string, unknown>): RuleTarget {
  return {
    property: reference(requiredString(node, "propertyAlias")),
    onMatch: buildActions(node["onMatch"]),
    onMismatch: buildActions(node["onMismatch"]),
  };
}

function buildActions(raw: unknown): PropertyActionSet {
  if (raw === null || raw === undefined) {
    return {};
  }

  const node = raw as Record<string, unknown>;

  return {
    visibility: (node["visibility"] as VisibilityAction | undefined) ?? "noChange",
    validation: (node["validation"] as ValidationAction | undefined) ?? "noChange",
    editability: (node["editability"] as EditabilityAction | undefined) ?? "noChange",
    validationMessage: (node["validationMessage"] as string | undefined) ?? null,
    warningMessage: (node["warningMessage"] as string | undefined) ?? null,
    helpMessage: (node["helpMessage"] as string | undefined) ?? null,
  };
}

function reference(alias: string): PropertyReference {
  return { propertyKey: keyForAlias(alias), alias, scope: "currentElement" };
}

describe("text projection", () => {
  it("renders a UTC date without a redundant fractional part", () => {
    // Matches the C# round-trip format, which omits a zero fraction. toISOString would
    // always emit ".000" and the two sides' contains/startsWith would disagree.
    expect(asText(normalizeValue("2026-03-01T09:30:00Z"))).toBe("2026-03-01T09:30:00Z");
  });
});

describe("emptiness fixtures", () => {
  // Property-editor-aware emptiness. The same corpus runs in xUnit, so an editor family
  // handled on one side and not the other fails CI.
  for (const node of loadCases("emptiness.json")) {
    it(caseName(node), () => {
      const editor = typeof node["editor"] === "string" ? node["editor"] : null;
      expect(isValueEmptyForEditor(editor, node["raw"])).toBe(node["expect"]);
    });
  }
});
