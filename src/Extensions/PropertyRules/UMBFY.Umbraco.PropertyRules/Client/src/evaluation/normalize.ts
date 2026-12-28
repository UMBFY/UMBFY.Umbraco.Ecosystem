/**
 * Turns a raw Umbraco property value into a {@link NormalizedValue}.
 *
 * This is one half of the client/server contract (ADR-0019 D6). It mirrors
 * `ValueNormalizer` in C# rule for rule, and the shared fixtures in
 * `src/Extensions/PropertyRules/fixtures` assert the two agree. Any change here must be
 * made in both places and covered by a fixture case.
 */

/** The value shape an operator sees after normalization. */
export type NormalizedValueKind = "empty" | "boolean" | "number" | "date" | "text" | "collection";

/** A property value reduced to a comparable shape. */
export interface NormalizedValue {
  readonly kind: NormalizedValueKind;
  readonly boolean?: boolean;
  readonly number?: number;
  /** Epoch milliseconds, UTC. */
  readonly date?: number;
  readonly text?: string;
  readonly items?: readonly string[];
}

/** The shared empty value. */
export const EMPTY: NormalizedValue = { kind: "empty" };

/**
 * Identity fields, in the order `ValueNormalizer.IdentityFields` lists them. An object
 * item contributes its first present field, which covers pickers, the Multi URL Picker,
 * tags and block layouts without special-casing each editor.
 */
const IDENTITY_FIELDS = [
  "key",
  "unique",
  "id",
  "udi",
  "contentKey",
  "mediaKey",
  "url",
  "value",
  "name",
] as const;

/**
 * The explicit date formats the C# side accepts. A free-text `new Date(...)` parse would
 * accept far more (and differ per browser), so the same six shapes are matched here and
 * nothing else.
 */
const DATE_PATTERN =
  /^(\d{4})-(\d{2})-(\d{2})(?:[T ](\d{2}):(\d{2})(?::(\d{2})(?:\.(\d{1,7}))?)?(Z|[+-]\d{2}:\d{2})?)?$/;

function fromBoolean(value: boolean): NormalizedValue {
  return { kind: "boolean", boolean: value };
}

function fromNumber(value: number): NormalizedValue {
  return Number.isFinite(value) ? { kind: "number", number: value } : EMPTY;
}

function fromDate(epochMs: number): NormalizedValue {
  return Number.isFinite(epochMs) ? { kind: "date", date: epochMs } : EMPTY;
}

function fromText(value: string | null | undefined): NormalizedValue {
  if (value === null || value === undefined || value.trim() === "") {
    return EMPTY;
  }
  return { kind: "text", text: value };
}

/**
 * Builds a collection. Null and blank items are dropped and items are trimmed; an empty
 * result normalizes to {@link EMPTY}, matching `NormalizedValue.FromCollection`.
 */
function fromCollection(items: readonly (string | null | undefined)[]): NormalizedValue {
  const cleaned = items
    .filter((item): item is string => typeof item === "string" && item.trim() !== "")
    .map((item) => item.trim());

  return cleaned.length === 0 ? EMPTY : { kind: "collection", items: cleaned };
}

/** True when the value carries nothing an editor would consider filled in. */
export function isEmptyValue(value: NormalizedValue): boolean {
  return value.kind === "empty";
}

/**
 * Canonical numeric text form, stripping trailing zeros. C# `decimal` preserves the scale
 * it parsed ("3.50" stays 3.50) while a JavaScript number does not, so the C# side
 * formats with the same canonical pattern. Without this the text operators would
 * disagree between the editor and publish.
 */
function numberToText(value: number): string {
  return String(value);
}

/**
 * Canonical date text form: `yyyy-MM-ddTHH:mm:ss[.fffffff]Z`, with the fractional part
 * omitted when it is zero. Matches the C# round-trip format `yyyy-MM-ddTHH:mm:ss.FFFFFFFK`
 * for a UTC value; `toISOString` would always emit `.000`.
 */
function dateToText(epochMs: number): string {
  const iso = new Date(epochMs).toISOString();
  return iso.endsWith(".000Z") ? `${iso.slice(0, -5)}Z` : iso;
}

/**
 * Text projection used by the text operators, so a number or date can still be matched
 * with `contains`.
 */
export function asText(value: NormalizedValue): string {
  switch (value.kind) {
    case "boolean":
      return value.boolean ? "true" : "false";
    case "number":
      return numberToText(value.number!);
    case "date":
      return dateToText(value.date!);
    case "text":
      return value.text!;
    case "collection":
      return (value.items ?? []).join(",");
    case "empty":
    default:
      return "";
  }
}

/**
 * Collection projection used by the collection operators, so a single value behaves as a
 * one-item collection.
 */
export function asItems(value: NormalizedValue): readonly string[] {
  switch (value.kind) {
    case "empty":
      return [];
    case "collection":
      return value.items ?? [];
    default:
      return [asText(value)];
  }
}

/** Normalizes a raw property value. */
export function normalizeValue(raw: unknown): NormalizedValue {
  return normalize(raw, 0);
}

function normalize(raw: unknown, depth: number): NormalizedValue {
  // Guard against a pathological nesting chain in imported or hand-edited values.
  if (depth > 4) {
    return EMPTY;
  }

  if (raw === null || raw === undefined) {
    return EMPTY;
  }

  if (typeof raw === "boolean") {
    return fromBoolean(raw);
  }

  if (typeof raw === "number") {
    return fromNumber(raw);
  }

  if (typeof raw === "bigint") {
    return fromNumber(Number(raw));
  }

  if (typeof raw === "string") {
    return normalizeString(raw, depth);
  }

  if (raw instanceof Date) {
    return fromDate(raw.getTime());
  }

  if (Array.isArray(raw)) {
    return fromCollection(raw.map((item) => itemKey(item, depth + 1)));
  }

  if (typeof raw === "object") {
    const key = objectIdentity(raw as Record<string, unknown>, 0);
    return key === null ? EMPTY : fromText(key);
  }

  return EMPTY;
}

function normalizeString(value: string, depth: number): NormalizedValue {
  if (value.trim() === "") {
    return EMPTY;
  }

  const trimmed = value.trim();

  // Umbraco persists True/False as "1"/"0"; the editor hands over a real boolean. Both
  // must reach the same normalized boolean or isTrue/isFalse would disagree between the
  // editor and publish.
  switch (trimmed) {
    case "1":
    case "true":
    case "True":
    case "TRUE":
      return fromBoolean(true);
    case "0":
    case "false":
    case "False":
    case "FALSE":
      return fromBoolean(false);
    default:
      break;
  }

  if (looksLikeJson(trimmed)) {
    const parsed = tryParseJson(trimmed);
    if (parsed.ok) {
      return normalize(parsed.value, depth + 1);
    }
  }

  const asNumber = tryParseNumber(trimmed);
  if (asNumber !== null) {
    return fromNumber(asNumber);
  }

  const asDate = tryParseDate(trimmed);
  if (asDate !== null) {
    return fromDate(asDate);
  }

  // Umbraco stores several multi-pickers as a comma-separated list of udis or keys. Only
  // split when a comma is actually present, so a sentence stays text.
  if (trimmed.includes(",")) {
    return fromCollection(trimmed.split(","));
  }

  return fromText(trimmed);
}

/** Reduces a collection item to the single key the collection operators compare. */
function itemKey(item: unknown, depth: number): string | null {
  if (depth > 5) {
    return null;
  }

  if (item === null || item === undefined) {
    return null;
  }

  if (typeof item === "string") {
    return item.trim() === "" ? null : item.trim();
  }

  if (typeof item === "boolean") {
    return item ? "true" : "false";
  }

  if (typeof item === "number") {
    return Number.isFinite(item) ? numberToText(item) : null;
  }

  if (!Array.isArray(item) && typeof item === "object") {
    return objectIdentity(item as Record<string, unknown>, 0);
  }

  const projected = asText(normalize(item, depth));
  return projected.trim() === "" ? null : projected;
}

function objectIdentity(obj: Record<string, unknown>, depth: number): string | null {
  if (depth > 5) {
    return null;
  }

  for (const field of IDENTITY_FIELDS) {
    const candidate = obj[field];

    if (candidate === null || candidate === undefined) {
      continue;
    }

    if (typeof candidate === "string") {
      if (candidate.trim() !== "") {
        return candidate.trim();
      }
      continue;
    }

    if (typeof candidate === "number") {
      if (Number.isFinite(candidate)) {
        return numberToText(candidate);
      }
      continue;
    }

    if (typeof candidate === "boolean") {
      return candidate ? "true" : "false";
    }

    if (!Array.isArray(candidate) && typeof candidate === "object") {
      const nested = objectIdentity(candidate as Record<string, unknown>, depth + 1);
      if (nested !== null) {
        return nested;
      }
    }
  }

  return null;
}

function looksLikeJson(value: string): boolean {
  if (value.length <= 1) {
    return false;
  }
  const first = value[0];
  const last = value[value.length - 1];
  return (first === "[" || first === "{") && (last === "]" || last === "}");
}

function tryParseJson(value: string): { ok: true; value: unknown } | { ok: false } {
  try {
    return { ok: true, value: JSON.parse(value) as unknown };
  } catch {
    return { ok: false };
  }
}

/**
 * Invariant-culture numeric parse only, so a comma is never read as a decimal separator.
 * `Number()` would accept "", "0x10", "Infinity" and whitespace, none of which C#'s
 * `NumberStyles.Float` accepts, so the accepted shape is matched explicitly.
 */
function tryParseNumber(value: string): number | null {
  if (!/^[+-]?(\d+(\.\d*)?|\.\d+)([eE][+-]?\d+)?$/.test(value)) {
    return null;
  }

  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : null;
}

/**
 * Parses the six explicit date formats the C# side accepts, assuming UTC when no offset
 * is given (`DateTimeStyles.AssumeUniversal`).
 */
function tryParseDate(value: string): number | null {
  const match = DATE_PATTERN.exec(value);
  if (match === null) {
    return null;
  }

  const [, year, month, day, hour, minute, second, fraction, offset] = match;

  // Reject the shapes the regex allows but the format list does not, so "2026-13-45"
  // cannot round-trip into a different month.
  const y = Number(year);
  const mo = Number(month);
  const d = Number(day);
  if (mo < 1 || mo > 12 || d < 1 || d > 31) {
    return null;
  }

  const ms = fraction === undefined ? 0 : Number(`0.${fraction}`) * 1000;
  const utc = Date.UTC(
    y,
    mo - 1,
    d,
    hour === undefined ? 0 : Number(hour),
    minute === undefined ? 0 : Number(minute),
    second === undefined ? 0 : Number(second),
    Math.round(ms),
  );

  if (!Number.isFinite(utc)) {
    return null;
  }

  // Calendar overflow: Date.UTC rolls 2026-02-30 into March, which the C# exact parse
  // would reject outright.
  const built = new Date(utc);
  if (built.getUTCFullYear() !== y || built.getUTCMonth() !== mo - 1 || built.getUTCDate() !== d) {
    return null;
  }

  if (offset === undefined || offset === "Z") {
    return utc;
  }

  const sign = offset[0] === "-" ? 1 : -1;
  const offsetMinutes = Number(offset.slice(1, 3)) * 60 + Number(offset.slice(4, 6));
  return utc + sign * offsetMinutes * 60_000;
}
