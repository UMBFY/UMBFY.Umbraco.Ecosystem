/**
 * Measures the client evaluator at the sizes the specification asks about, so the editor's
 * cost per keystroke is a recorded number rather than an assumption.
 *
 * The thresholds are deliberately loose — far above what the evaluator actually costs — so
 * they catch an algorithmic regression without flaking on a loaded CI runner. Each test
 * logs what it measured; the figures in docs/packages/PropertyRules/STATUS.md come from
 * running this file.
 */
import { describe, expect, it } from "vitest";
import { lookupFrom, resolveRules, type PropertyValueLookup } from "./resolve";
import type { PropertyRule } from "./types";

const WARMUP = 50;
const ITERATIONS = 500;

function measure(work: () => void): number {
  for (let i = 0; i < WARMUP; i += 1) work();
  const started = performance.now();
  for (let i = 0; i < ITERATIONS; i += 1) work();
  return ((performance.now() - started) * 1000) / ITERATIONS;
}

const key = (index: number): string =>
  `00000000-0000-4000-8000-${String(index + 1).padStart(12, "0")}`;

const reference = (index: number) => ({ propertyKey: key(index), alias: `property${index}` });

function manyRules(count: number): PropertyRule[] {
  return Array.from({ length: count }, (_unused, i) => ({
    id: key(i),
    contentTypeKey: key(999),
    name: `rule ${i}`,
    enabled: true,
    priority: 100 + i,
    condition: {
      logic: "and" as const,
      conditions: [{ source: reference((i + 1) % 100), operator: "isNotEmpty", values: [] }],
    },
    targets: [
      {
        property: reference(i),
        onMatch: { visibility: "show" as const },
        onMismatch: { visibility: "hide" as const },
      },
    ],
  }));
}

function manyValues(count: number, flip = false): PropertyValueLookup {
  const values = new Map<string, unknown>();
  for (let i = 0; i < count; i += 1) {
    values.set(key(i), (i % 2 === 0) !== flip ? `value ${i}` : null);
  }
  return lookupFrom(values);
}

describe("evaluator performance", () => {
  it("resolves the acceptance scenario in well under a frame", () => {
    const rules = manyRules(1);
    const lookup = manyValues(10);

    const micros = measure(() => resolveRules(rules, lookup));

    console.log(`acceptance scenario (1 rule): ${micros.toFixed(2)} us per resolve`);
    expect(micros).toBeLessThan(500);
  });

  it("resolves 100 rules over 100 properties", () => {
    const rules = manyRules(100);
    const lookup = manyValues(100);

    const micros = measure(() => resolveRules(rules, lookup));

    console.log(`100 rules / 100 properties: ${micros.toFixed(2)} us per resolve`);
    expect(micros).toBeLessThan(20_000);
  });

  it("scales linearly from 10 rules to 100, not quadratically", () => {
    const few = manyRules(10);
    const many = manyRules(100);
    const lookup = manyValues(100);

    const ten = measure(() => resolveRules(few, lookup));
    const hundred = measure(() => resolveRules(many, lookup));
    const ratio = hundred / Math.max(ten, 0.0001);

    console.log(
      `10 rules: ${ten.toFixed(2)} us; 100 rules: ${hundred.toFixed(2)} us; ratio ${ratio.toFixed(1)}x`,
    );
    expect(ratio).toBeLessThan(30);
  });

  it("resolves a page of 50 block instances", () => {
    const rules = manyRules(20);
    const instances = Array.from({ length: 50 }, (_unused, i) => manyValues(100, i % 2 === 0));

    const micros = measure(() => {
      for (const instance of instances) resolveRules(rules, instance);
    });

    console.log(
      `50 block instances x 20 rules: ${micros.toFixed(2)} us per page, ` +
        `${(micros / 50).toFixed(2)} us per instance`,
    );
    expect(micros).toBeLessThan(100_000);
  });
});
