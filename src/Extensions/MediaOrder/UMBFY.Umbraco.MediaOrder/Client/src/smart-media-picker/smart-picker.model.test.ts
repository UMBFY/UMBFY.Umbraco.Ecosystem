import { describe, expect, it } from "vitest";
import {
  checkFiles,
  mergeSelection,
  parseConfig,
  parseExtensions,
  resolvePattern,
  type MediaPickerEntry,
  type UploadedMedia,
} from "./smart-picker.model.js";

const config = (values: Record<string, unknown> = {}) => parseConfig((alias) => values[alias]);
let n = 0;
const key = () => `k${++n}`;
const entry = (mediaKey: string): MediaPickerEntry => ({ key: `e-${mediaKey}`, mediaKey, mediaTypeAlias: "Image", focalPoint: null, crops: [] });
const up = (mediaKey: string, name = mediaKey, mediaTypeKey: string | null = "img"): UploadedMedia => ({ mediaKey, name, mediaTypeAlias: "Image", mediaTypeKey });

describe("configuration", () => {
  it("reads native and smart settings with safe defaults", () => {
    const c = config({ multiple: true, validationLimit: { min: 1, max: 5 }, filter: "a,b", allowedExtensions: ".JPG, png;webp", maxFileSizeMb: "2" });
    expect(c).toMatchObject({ multiple: true, min: 1, max: 5, allowedMediaTypeKeys: ["a", "b"], allowedExtensions: ["jpg", "png", "webp"], allowUploadFolder: true });
    expect(c.maxFileSizeBytes).toBe(2 * 1024 * 1024);
    expect(config({}).max).toBe(1); // single picker
    expect(config({ multiple: true }).max).toBe(Infinity);
    expect(config({ folderConflict: "overwrite" }).folderConflict).toBe("merge");
  });

  it("ignores junk extensions", () => {
    expect(parseExtensions("jpg, ../exe, , .PNG, toolongextension")).toEqual(["jpg", "png"]);
  });
});

describe("destination patterns", () => {
  const now = new Date("2026-03-05T10:00:00Z");
  it("expands tokens using the stable content key", () => {
    expect(resolvePattern("Products/{ContentKey}", { contentKey: "abc", now }).segments).toEqual(["Products", "abc"]);
    expect(resolvePattern("Campaigns/{Year}/{Month}", { now }).segments).toEqual(["Campaigns", "2026", "03"]);
  });
  it("falls back to the base folder for unsaved content", () => {
    expect(resolvePattern("Products/{ContentKey}", { contentKey: "abc", isNew: true })).toEqual({ segments: [], usedFallback: true });
    expect(resolvePattern("Products/{ContentKey}", {})).toEqual({ segments: [], usedFallback: true });
  });
  it("drops traversal and unknown tokens", () => {
    expect(resolvePattern("../Media/{Unknown}/x", { now }).segments).toEqual(["Media", "x"]);
  });
});

describe("file checks", () => {
  it("applies property extensions and size", () => {
    const c = config({ allowedExtensions: "jpg", maxFileSizeMb: 1 });
    const big = new File([new Uint8Array(2 * 1024 * 1024)], "big.jpg");
    const result = checkFiles([new File(["x"], "a.jpg"), new File(["x"], "b.pdf"), big, new File([], "empty.jpg")], c);
    expect(result.accepted.map((f) => f.name)).toEqual(["a.jpg"]);
    expect(result.rejected.map((r) => r.name)).toEqual(["b.pdf", "big.jpg", "empty.jpg"]);
  });
});

describe("selection after upload", () => {
  it("multiple: keeps existing items, appends in order and removes duplicates", () => {
    const r = mergeSelection([entry("m1")], [up("m2"), up("m1"), up("m3")], config({ multiple: true }), key);
    expect(r.value.map((e) => e.mediaKey)).toEqual(["m1", "m2", "m3"]);
    expect(r.notSelected).toEqual([{ name: "m1", reason: "Already selected" }]);
  });

  it("multiple: never truncates silently at the maximum", () => {
    const r = mergeSelection([entry("m1")], [up("m2"), up("m3"), up("m4")], config({ multiple: true, validationLimit: { max: 2 } }), key);
    expect(r.value.map((e) => e.mediaKey)).toEqual(["m1", "m2"]);
    expect(r.notSelected.map((x) => x.name)).toEqual(["m3", "m4"]);
  });

  it("respects accepted media types", () => {
    const r = mergeSelection([], [up("m1", "a", "img"), up("m2", "b", "pdf")], config({ multiple: true, filter: "img" }), key);
    expect(r.value.map((e) => e.mediaKey)).toEqual(["m1"]);
    expect(r.notSelected[0].name).toBe("b");
  });

  it("single: selects exactly one upload, never an arbitrary one of many", () => {
    expect(mergeSelection([entry("old")], [up("m1")], config(), key).value.map((e) => e.mediaKey)).toEqual(["m1"]);
    const many = mergeSelection([entry("old")], [up("m1"), up("m2")], config(), key);
    expect(many.value.map((e) => e.mediaKey)).toEqual(["old"]);
    expect(many.notSelected).toHaveLength(2);
  });

  it("creates native Media Picker entries", () => {
    const [e] = mergeSelection([], [up("m1")], config({ multiple: true }), () => "fixed").value;
    expect(e).toEqual({ key: "fixed", mediaKey: "m1", mediaTypeAlias: "Image", focalPoint: null, crops: [] });
  });
});
