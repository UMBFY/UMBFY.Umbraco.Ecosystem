/** A read-only projection of the native saved/local workspace and native GET response.
 * Never send values to Collaboration transport, persist them or attempt to merge complex editors. */
type Scalar = string | number | boolean | null;
type InputRecord = Record<string, unknown>;
type SnapshotEntry = {
  alias: string; culture: string | null; segment: string | null; editorAlias: string;
  signature?: string; preview?: Scalar; comparable: boolean;
};
export interface ReviewSnapshot { unique: string; entries: Map<string, SnapshotEntry>; }
export type ReviewStatus = "local-only" | "remote-only" | "same-value" | "overlap" | "manual";
export interface ReviewField {
  key: string; alias: string; culture: string | null; segment: string | null;
  status: ReviewStatus; manualOnly: boolean;
  original?: Scalar; mine?: Scalar; latest?: Scalar;
}
export interface ReviewComparison {
  culture: string | null;
  fields: ReviewField[];
  truncated: boolean;
}
const scalarEditors = new Set(["Umbraco.TextBox", "Umbraco.TextArea", "Umbraco.Integer", "Umbraco.Decimal", "Umbraco.TrueFalse"]);
const MAX_FIELDS = 2000;
const MAX_PREVIEW = 4000;
const MAX_NODES = 5000;
const MAX_TEXT = 128_000;

function record(value: unknown): InputRecord | undefined {
  return value && typeof value === "object" && !Array.isArray(value) ? value as InputRecord : undefined;
}
function nullableString(value: unknown): string | null | undefined {
  return value == null || value === "" ? null : typeof value === "string" ? value : undefined;
}
function scalar(value: unknown): value is Scalar {
  return value === null || typeof value === "string" || typeof value === "boolean" ||
    (typeof value === "number" && Number.isFinite(value));
}

/** Bounded, key-order-independent equality for JSON data. Unknown/large data must not be called equal. */
function signature(value: unknown): string | undefined {
  if (value === undefined) return "undefined"; // Native empty value is distinct from null or a missing field.
  let count = 0;
  let text = 0;
  const visit = (v: unknown, depth: number): string => {
    if (++count > MAX_NODES || depth > 32) throw new Error("Unsupported value");
    if (scalar(v)) {
      if (typeof v === "string" && (text += v.length) > MAX_TEXT) throw new Error("Large value");
      return JSON.stringify(v);
    }
    if (Array.isArray(v)) return "[" + v.map(x => visit(x, depth + 1)).join(",") + "]";
    const obj = record(v);
    if (!obj || Object.getPrototypeOf(obj) !== Object.prototype) throw new Error("Unsupported value");
    return "{" + Object.keys(obj).sort().map(key => {
      if ((text += key.length) > MAX_TEXT) throw new Error("Large value");
      return JSON.stringify(key) + ":" + visit(obj[key], depth + 1);
    }).join(",") + "}";
  };
  try { return visit(value, 0); } catch { return undefined; }
}

export function snapshotReviewData(data: unknown, expectedKey: string): ReviewSnapshot | undefined {
  const obj = record(data);
  const unique = obj?.unique ?? obj?.id;
  if (typeof unique !== "string" || unique.toLowerCase() !== expectedKey.toLowerCase() ||
      obj?.isTrashed === true || !Array.isArray(obj?.values) || obj.values.length > MAX_FIELDS) return undefined;
  const entries = new Map<string, SnapshotEntry>();
  for (const raw of obj.values) {
    const item = record(raw);
    if (!item || typeof item.alias !== "string" || !item.alias || typeof item.editorAlias !== "string") return undefined;
    const culture = nullableString(item.culture);
    const segment = nullableString(item.segment);
    if (culture === undefined || segment === undefined) return undefined;
    const key = JSON.stringify([item.alias, culture?.toLowerCase() ?? null, segment]);
    // A duplicate alias/culture/segment cannot be safely identified.
    if (entries.has(key)) return undefined;
    const value = item.value;
    const comparable = segment === null && scalarEditors.has(item.editorAlias) && scalar(value) &&
      !(typeof value === "string" && value.length > MAX_PREVIEW);
    entries.set(key, { alias: item.alias, culture, segment, editorAlias: item.editorAlias,
      signature: signature(value), comparable, ...(comparable ? { preview: value } : {}) });
  }
  return { unique, entries };
}

function equal(a?: SnapshotEntry, b?: SnapshotEntry): boolean | undefined {
  if (!a || !b) return a === b;
  if (a.editorAlias !== b.editorAlias) return false;
  if (a.signature === undefined || b.signature === undefined) return undefined;
  return a.signature === b.signature;
}

/** Includes shared fields plus only the selected authorized variant; segments are always manual-only. */
export function compareReviewSnapshots(original: ReviewSnapshot, mine: ReviewSnapshot, latest: ReviewSnapshot,
  culture: string | null): ReviewComparison | undefined {
  if (original.unique.toLowerCase() !== mine.unique.toLowerCase() || original.unique.toLowerCase() !== latest.unique.toLowerCase()) return undefined;
  const keys = new Set([...original.entries.keys(), ...mine.entries.keys(), ...latest.entries.keys()]);
  const fields: ReviewField[] = [];
  const normalizedCulture = culture?.toLowerCase() ?? null;
  for (const key of keys) {
    const base = original.entries.get(key), local = mine.entries.get(key), remote = latest.entries.get(key);
    const item = base ?? local ?? remote;
    if (!item || (item.culture !== null && item.culture.toLowerCase() !== normalizedCulture)) continue;
    const localMatch = equal(base, local), remoteMatch = equal(base, remote);
    if (localMatch === true && remoteMatch === true) continue;
    const sameEdit = equal(local, remote);
    const safe = [base, local, remote].every(entry => !entry || (entry.comparable && entry.editorAlias === item.editorAlias));
    const status: ReviewStatus = localMatch === undefined || remoteMatch === undefined || sameEdit === undefined ? "manual" :
      localMatch ? "remote-only" : remoteMatch ? "local-only" : sameEdit ? "same-value" : "overlap";
    const manualOnly = status === "manual" || !safe || !base || !local || !remote;
    fields.push({ key, alias: item.alias, culture: item.culture, segment: item.segment, status, manualOnly,
      ...(!manualOnly ? { original: base.preview, mine: local.preview, latest: remote.preview } : {}) });
  }
  const rank: Record<ReviewStatus, number> = { overlap: 0, manual: 1, "remote-only": 2, "local-only": 3, "same-value": 4 };
  fields.sort((a, b) => rank[a.status] - rank[b.status] || a.alias.localeCompare(b.alias));
  return { culture, fields: fields.slice(0, 100), truncated: fields.length > 100 };
}

/** Reject a stale read of comparable fields; uninspectable fields remain manual-only. */
export function snapshotsMatch(a: ReviewSnapshot, b: ReviewSnapshot | undefined): boolean {
  return !!b && a.unique.toLowerCase() === b.unique.toLowerCase() && a.entries.size === b.entries.size &&
    [...a.entries].every(([key, item]) => {
      const other = b.entries.get(key);
      // Unknown values are manual-only in the read-only review. They must not
      // prevent comparison of unrelated known fields, nor be represented as equal.
      return equal(item, other) === true ||
        (!!other && item.editorAlias === other.editorAlias && item.signature === undefined && other.signature === undefined);
    });
}

export function reviewStatusLabel(status: ReviewStatus): string {
  return { "local-only": "Only your edit", "remote-only": "New saved edit", "same-value": "Same edit", overlap: "Both edited", manual: "Manual review" }[status];
}

export function scalarText(value?: Scalar): string {
  return value === undefined ? "Not present" : value === null ? "Empty" : value === "" ? "Empty text" : String(value);
}
