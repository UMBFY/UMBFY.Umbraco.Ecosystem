import { describe, expect, it } from "vitest";
import { findFirstAllowedMedia, type MediaTreeNode } from "./first-allowed-media.js";

const find = (tree: Record<string, MediaTreeNode[]>) =>
  findFirstAllowedMedia(async (parent) => tree[parent ?? "root"] ?? []);

describe("first allowed media", () => {
  it("is the first allowed folder in the sidebar", async () => {
    expect(await find({ root: [{ unique: "press" }, { unique: "team" }] })).toBe("press");
  });

  it("is found below folders the user has no access to", async () => {
    const tree = {
      root: [{ unique: "shared", noAccess: true }, { unique: "press" }],
      shared: [{ unique: "region", noAccess: true }],
      region: [{ unique: "team" }],
    };
    expect(await find(tree)).toBe("team");
  });

  it("moves on when a folder leads nowhere, and is undefined when nothing is allowed", async () => {
    expect(await find({ root: [{ unique: "shared", noAccess: true }, { unique: "press" }] })).toBe("press");
    expect(await find({ root: [] })).toBeUndefined();
  });
});
