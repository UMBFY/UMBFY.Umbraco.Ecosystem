import { describe, expect, it } from "vitest";
import { buildSelection } from "./folder-selection.js";
import { countFolders, hashFiles, toHex } from "./file-hash.js";

const sel = (entries: Array<[string, string]>) =>
  buildSelection(entries.map(([p, c]) => ({ relativePath: p, file: new File([c], p.split("/").pop()!) })));

describe("file hashing", () => {
  it("hashes identical content identically and skips oversized files", async () => {
    const selection = sel([
      ["S/a.txt", "same"],
      ["S/b.txt", "same"],
      ["S/c.txt", "different"],
      ["S/big.txt", "x".repeat(100)],
    ]);
    const hashes = await hashFiles(selection.files, { maxFileBytes: 50 });
    const byPath = new Map(selection.files.map((f) => [f.relativePath, hashes.get(f.clientItemId)]));
    expect(byPath.get("S/a.txt")).toBe(byPath.get("S/b.txt"));
    expect(byPath.get("S/a.txt")).not.toBe(byPath.get("S/c.txt"));
    expect(byPath.get("S/a.txt")).toMatch(/^[0-9a-f]{64}$/);
    expect(byPath.get("S/big.txt")).toBeUndefined();
  });

  it("stops at the total budget", async () => {
    const selection = sel([["S/a.txt", "1234"], ["S/b.txt", "5678"], ["S/c.txt", "9012"]]);
    expect((await hashFiles(selection.files, { maxTotalBytes: 8 })).size).toBe(2);
  });

  it("formats hex and counts implied folders", () => {
    expect(toHex(new Uint8Array([0, 15, 255]).buffer)).toBe("000fff");
    expect(countFolders(sel([["A/x.txt", ""], ["A/B/y.txt", ""], ["A/B/C/z.txt", ""], ["A/b/w.txt", ""]]).files)).toBe(3);
  });
});
