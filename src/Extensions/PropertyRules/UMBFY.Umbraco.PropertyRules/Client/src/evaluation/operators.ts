/**
 * Applies one operator to a normalized value. Mirrors `OperatorEvaluator` in C# operator
 * for operator; the shared fixtures assert the two agree (ADR-0019 D6).
 *
 * Side-effect free and deterministic. A comparison that cannot be made — a missing
 * comparison value, an unparseable number, an invalid pattern — returns `false`, so an
 * ill-formed condition never accidentally matches and reveals or requires a property.
 */

import type { ConditionOperator } from "./types.js";
import {
  asItems,
  asText,
  isEmptyValue,
  normalizeValue,
  type NormalizedValue,
} from "./normalize.js";

/**
 * Longest input a regex operator will examine. A pattern with catastrophic backtracking is
 * quadratic or worse in input length, so the input is capped.
 */
export const MAX_REGEX_INPUT_LENGTH = 2048;

/** Longest author-supplied regex pattern accepted. */
export const MAX_REGEX_PATTERN_LENGTH = 512;

/**
 * JavaScript cannot time a synchronous regex out the way .NET can, so the only defences
 * here are the length caps above and this heuristic: a quantifier applied to a group that
 * itself contains a quantifier is the shape that backtracks catastrophically. Such a
 * pattern is refused on the client rather than risking a stalled editor tab.
 *
 * The server keeps its real 100 ms timeout and remains authoritative for publish
 * validation, so refusing here costs only the live preview.
 */
const NESTED_QUANTIFIER = /\([^)]*[+*}][^)]*\)\s*[+*{]/;

/** Reasons the client declines to run a pattern. Surfaced to the rule author, not editors. */
export type RegexRefusal = "patternTooLong" | "inputTooLong" | "invalidPattern" | "unsafePattern";

/** Compiles an author-supplied pattern under the client's limits. */
export function compileRegex(
  pattern: string,
): { readonly ok: true; readonly regex: RegExp } | { readonly ok: false; readonly reason: RegexRefusal } {
  if (pattern.length > MAX_REGEX_PATTERN_LENGTH) {
    return { ok: false, reason: "patternTooLong" };
  }

  if (NESTED_QUANTIFIER.test(pattern)) {
    return { ok: false, reason: "unsafePattern" };
  }

  try {
    // No "u" flag: it would reject patterns .NET accepts, and the server is the authority
    // on whether a pattern is valid at all.
    return { ok: true, regex: new RegExp(pattern, "i") };
  } catch {
    return { ok: false, reason: "invalidPattern" };
  }
}

/** Evaluates an operator against a normalized value. */
export function evaluateOperator(
  operator: ConditionOperator,
  value: NormalizedValue,
  comparisons: readonly string[] = [],
): boolean {
  switch (operator) {
    case "isEmpty":
      return isEmptyValue(value);
    case "isNotEmpty":
      return !isEmptyValue(value);

    case "isTrue":
      return asBoolean(value) === true;
    case "isFalse":
      return asBoolean(value) === false;

    case "equals":
      return equalsAny(value, comparisons);
    case "notEquals":
      return comparisons.length > 0 && !equalsAny(value, comparisons);

    case "contains": {
      const needle = textOperand(comparisons);
      return needle !== null && fold(asText(value)).includes(fold(needle));
    }
    case "notContains": {
      const needle = textOperand(comparisons);
      return needle !== null && !fold(asText(value)).includes(fold(needle));
    }
    case "startsWith": {
      const prefix = textOperand(comparisons);
      return prefix !== null && fold(asText(value)).startsWith(fold(prefix));
    }
    case "endsWith": {
      const suffix = textOperand(comparisons);
      return suffix !== null && fold(asText(value)).endsWith(fold(suffix));
    }
    case "matchesRegex":
      return matchesRegex(value, comparisons);

    case "greaterThan": {
      const result = compare(value, comparisons);
      return result !== null && result > 0;
    }
    case "greaterThanOrEqual": {
      const result = compare(value, comparisons);
      return result !== null && result >= 0;
    }
    case "lessThan": {
      const result = compare(value, comparisons);
      return result !== null && result < 0;
    }
    case "lessThanOrEqual": {
      const result = compare(value, comparisons);
      return result !== null && result <= 0;
    }
    case "after": {
      const result = compareDates(value, comparisons);
      return result !== null && result > 0;
    }
    case "before": {
      const result = compareDates(value, comparisons);
      return result !== null && result < 0;
    }
    case "between":
      return between(value, comparisons);

    case "containsAny":
      return comparisons.length > 0 && asItems(value).some((item) => containsItem(comparisons, item));
    case "containsAll":
      return (
        comparisons.length > 0 &&
        comparisons.every((expected) => containsItem(asItems(value), expected))
      );
    case "containsNone":
      return comparisons.length > 0 && !asItems(value).some((item) => containsItem(comparisons, item));

    case "countEquals": {
      const expected = countOperand(comparisons);
      return expected !== null && asItems(value).length === expected;
    }
    case "countGreaterThan": {
      const expected = countOperand(comparisons);
      return expected !== null && asItems(value).length > expected;
    }
    case "countLessThan": {
      const expected = countOperand(comparisons);
      return expected !== null && asItems(value).length < expected;
    }

    default:
      return false;
  }
}

/**
 * Case folding for the text operators. .NET's `OrdinalIgnoreCase` folds with the invariant
 * culture; `toLowerCase` matches it for every character an alias or editorial comparison
 * value realistically contains.
 */
function fold(value: string): string {
  return value.toLowerCase();
}

/**
 * Boolean projection. A True/False property is boolean; an empty value is treated as false,
 * which is what an editor sees for an unticked checkbox that has never been saved. Any
 * other filled-in value is true, matching the editor's own truthiness.
 */
function asBoolean(value: NormalizedValue): boolean | null {
  switch (value.kind) {
    case "boolean":
      return value.boolean ?? null;
    case "empty":
      return false;
    case "number":
      return value.number !== 0;
    default:
      return true;
  }
}

function equalsAny(value: NormalizedValue, comparisons: readonly string[]): boolean {
  if (comparisons.length === 0) {
    // "equals nothing" is only true for an empty value, which keeps the operator total
    // rather than silently false.
    return isEmptyValue(value);
  }

  return comparisons.some((comparison) => valueEquals(value, comparison));
}

function valueEquals(value: NormalizedValue, comparison: string): boolean {
  const other = normalizeValue(comparison);

  if (isEmptyValue(value) || isEmptyValue(other)) {
    return isEmptyValue(value) && isEmptyValue(other);
  }

  // Compare on the richer of the two shapes so "1" equals a real boolean true and "5.0"
  // equals the number 5.
  if (value.kind === "boolean" || other.kind === "boolean") {
    return asBoolean(value) === asBoolean(other);
  }

  if (value.kind === "number" && other.kind === "number") {
    return value.number === other.number;
  }

  if (value.kind === "date" && other.kind === "date") {
    return value.date === other.date;
  }

  if (value.kind === "collection" || other.kind === "collection") {
    const left = asItems(value);
    const right = asItems(other);
    return left.length === right.length && left.every((item, index) => fold(item) === fold(right[index]!));
  }

  return fold(asText(value)) === fold(asText(other));
}

function textOperand(comparisons: readonly string[]): string | null {
  const first = comparisons[0];
  return first !== undefined && first !== "" ? first : null;
}

function countOperand(comparisons: readonly string[]): number | null {
  const first = comparisons[0];
  if (first === undefined || !/^[+-]?\d+$/.test(first.trim())) {
    return null;
  }
  const parsed = Number(first.trim());
  return Number.isSafeInteger(parsed) ? parsed : null;
}

function matchesRegex(value: NormalizedValue, comparisons: readonly string[]): boolean {
  const pattern = textOperand(comparisons);
  if (pattern === null) {
    return false;
  }

  const input = asText(value);
  if (input.length > MAX_REGEX_INPUT_LENGTH) {
    // Refuse rather than truncate: a truncated match is a different answer, and silently
    // answering a different question is worse than answering none.
    return false;
  }

  const compiled = compileRegex(pattern);
  return compiled.ok ? compiled.regex.test(input) : false;
}

/**
 * Ordered comparison. Numbers compare numerically, dates chronologically; anything else
 * falls back to ordinal text so a dropdown of sizes still orders predictably. Returns null
 * when no comparison is possible.
 */
function compare(value: NormalizedValue, comparisons: readonly string[]): number | null {
  const first = comparisons[0];
  if (first === undefined || isEmptyValue(value)) {
    return null;
  }

  const other = normalizeValue(first);
  if (isEmptyValue(other)) {
    return null;
  }

  if (value.kind === "number" && other.kind === "number") {
    return sign(value.number! - other.number!);
  }

  if (value.kind === "date" && other.kind === "date") {
    return sign(value.date! - other.date!);
  }

  return compareText(asText(value), asText(other));
}

function compareDates(value: NormalizedValue, comparisons: readonly string[]): number | null {
  const first = comparisons[0];
  if (first === undefined || value.kind !== "date") {
    return null;
  }

  const other = normalizeValue(first);
  return other.kind === "date" ? sign(value.date! - other.date!) : null;
}

function between(value: NormalizedValue, comparisons: readonly string[]): boolean {
  if (comparisons.length < 2 || isEmptyValue(value)) {
    return false;
  }

  const low = normalizeValue(comparisons[0]!);
  const high = normalizeValue(comparisons[1]!);

  if (value.kind === "number" && low.kind === "number" && high.kind === "number") {
    // Inclusive, and tolerant of the bounds being authored the wrong way round.
    return inRange(value.number!, low.number!, high.number!);
  }

  if (value.kind === "date" && low.kind === "date" && high.kind === "date") {
    return inRange(value.date!, low.date!, high.date!);
  }

  return false;
}

function inRange(value: number, a: number, b: number): boolean {
  return value >= Math.min(a, b) && value <= Math.max(a, b);
}

function containsItem(haystack: readonly string[], needle: string): boolean {
  return haystack.some((candidate) => fold(candidate) === fold(needle));
}

function compareText(left: string, right: string): number {
  const a = fold(left);
  const b = fold(right);
  if (a === b) {
    return 0;
  }
  return a < b ? -1 : 1;
}

function sign(delta: number): number {
  if (delta === 0) {
    return 0;
  }
  return delta < 0 ? -1 : 1;
}
