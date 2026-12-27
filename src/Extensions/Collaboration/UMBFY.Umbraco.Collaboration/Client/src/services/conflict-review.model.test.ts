import { describe, expect, it } from "vitest";
import { compareReviewSnapshots, snapshotReviewData, snapshotsMatch, scalarText } from "./conflict-review.model.js";
const key = "d40c6c5f-b9e5-4925-b14f-59894828ee02";
const value = (alias: string, val: unknown, culture: string | null = null, editorAlias = "Umbraco.TextBox", segment: string | null = null) =>
  ({ alias, value: val, culture, editorAlias, segment });
const snapshot = (...values: ReturnType<typeof value>[]) => snapshotReviewData({ unique: key, values }, key)!;

describe("read-only conflict review", () => {
  it("classifies local-only, remote-only, equal and overlapping edits", () => {
    const base = snapshot(value("title", "A"), value("summary", "B"), value("tagline", "C"), value("heading", "D"));
    const mine = snapshot(value("title", "mine"), value("summary", "B"), value("tagline", "same"), value("heading", "mine"));
    const latest = snapshot(value("title", "latest"), value("summary", "latest"), value("tagline", "same"), value("heading", "D"));
    const rows = compareReviewSnapshots(base, mine, latest, null)?.fields;
    expect(rows?.map(row => [row.alias, row.status])).toEqual([
      ["title", "overlap"], ["summary", "remote-only"], ["heading", "local-only"], ["tagline", "same-value"],
    ]);
    expect(rows?.[0]).toMatchObject({ original: "A", mine: "mine", latest: "latest", manualOnly: false });
  });
  it("filters other cultures and treats complex or segmented editors as manual-only", () => {
    const base = snapshot(value("title", "English", "en-GB"), value("title", "Arabic", "ar-SA"),
      value("blocks", [{ id: 1 }], null, "Umbraco.BlockGrid"), value("seg", "A", "ar-SA", "Umbraco.TextBox", "mobile"));
    const mine = snapshot(value("title", "My English", "en-GB"), value("title", "Arabic", "ar-SA"),
      value("blocks", [{ id: 1 }], null, "Umbraco.BlockGrid"), value("seg", "B", "ar-SA", "Umbraco.TextBox", "mobile"));
    const latest = snapshot(value("title", "New English", "en-GB"), value("title", "New Arabic", "ar-SA"),
      value("blocks", [{ id: 2 }], null, "Umbraco.BlockGrid"), value("seg", "C", "ar-SA", "Umbraco.TextBox", "mobile"));
    const rows = compareReviewSnapshots(base, mine, latest, "ar-SA")!.fields;
    expect(rows.map(r => [r.alias, r.culture])).toEqual([["seg", "ar-SA"], ["blocks", null], ["title", "ar-SA"]]);
    expect(rows[0].manualOnly).toBe(true);
    expect(rows[1].latest).toBeUndefined();
    expect(rows[2].latest).toBe("New Arabic");
  });
  it("does not render complex, unknown, missing or huge values", () => {
    const base = snapshot(value("a", "old", null, "Custom.Secret"), value("b", "old"));
    const mine = snapshot(value("a", "private", null, "Custom.Secret"), value("b", "x".repeat(5000)));
    const latest = snapshot(value("a", "remote", null, "Custom.Secret"));
    const result = compareReviewSnapshots(base, mine, latest, null)!;
    expect(result.fields.every(f => f.manualOnly && f.mine === undefined && f.latest === undefined)).toBe(true);
  });
  it("rejects wrong resource, duplicate keys and late local changes", () => {
    const data = { id: key, values: [value("title", "mine")] };
    const base = snapshotReviewData(data, key)!;
    expect(snapshotReviewData(data, "other")).toBeUndefined();
    expect(snapshotReviewData({ ...data, values: [value("title", "a"), value("title", "b")] }, key)).toBeUndefined();
    expect(snapshotsMatch(base, snapshot(value("title", "mine")))).toBe(true);
    expect(snapshotsMatch(base, snapshot(value("title", "new")))).toBe(false);
    expect(scalarText(false)).toBe("false");
    expect(scalarText(null)).toBe("Empty");
  });
  it("ignores JSON object key order and never claims unknown values are equal", () => {
    const a = snapshot(value("complex", { a: 1, b: 2 }, null, "Umbraco.BlockList"));
    const b = snapshot(value("complex", { b: 2, a: 1 }, null, "Umbraco.BlockList"));
    expect(compareReviewSnapshots(a, b, b, null)?.fields).toEqual([]);
    const unknown = snapshot(value("complex", { value: "x".repeat(130000) }, null, "Umbraco.BlockList"));
    expect(compareReviewSnapshots(unknown, unknown, unknown, null)?.fields[0].status).toBe("manual");
    expect(snapshotsMatch(unknown, unknown)).toBe(true);
    // If an unknown field becomes comparable or changes editor identity, re-run the review.
    expect(snapshotsMatch(unknown, b)).toBe(false);
    const empty = snapshot(value("empty", undefined));
    expect(snapshotsMatch(empty, snapshot(value("empty", undefined)))).toBe(true);
    expect(snapshotsMatch(empty, snapshot(value("empty", null)))).toBe(false);
  });
});
