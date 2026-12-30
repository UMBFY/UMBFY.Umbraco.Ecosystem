import { describe, expect, it } from "vitest";
import { isInsideStartNodes, markNoAccess, mediaPickerStartCandidates, trimToStartNode } from "./media-picker-start-location.js";

const uniques = (options: Partial<Parameters<typeof mediaPickerStartCandidates>[0]>) =>
  mediaPickerStartCandidates({ hasMediaRootAccess: false, startNodes: [], ...options }).map((c) => c.unique);

describe("media picker initial location", () => {
  it("opens the assigned folder when Media root access is denied", () => {
    expect(uniques({ startNodes: ["team"] })).toEqual(["team"]);
  });

  it("opens at the root, which lists every assigned folder, when there are several", () => {
    expect(uniques({ startNodes: ["team", "press"] })).toEqual([]);
  });

  it("only reopens a remembered folder for a restricted user after checking access", () => {
    expect(mediaPickerStartCandidates({ remembered: "last", hasMediaRootAccess: false, startNodes: ["team"] })).toEqual([
      { unique: "last", checkAccess: true },
      { unique: "team", checkAccess: false },
    ]);
    expect(mediaPickerStartCandidates({ remembered: "last", hasMediaRootAccess: true, startNodes: [] })).toEqual([
      { unique: "last", checkAccess: false },
    ]);
  });

  it("prefers the start node configured on the property over the user's own", () => {
    expect(uniques({ configured: "configured", startNodes: ["team"] })).toEqual(["configured"]);
    expect(uniques({ configured: "configured", hasMediaRootAccess: true })).toEqual(["configured"]);
  });
});

describe("start node access", () => {
  it("covers a start node and everything below it, not what is above or beside it", () => {
    expect(isInsideStartNodes("team", ["shared"], false, ["team"])).toBe(true);
    expect(isInsideStartNodes("sub", ["shared", "team"], false, ["team"])).toBe(true);
    expect(isInsideStartNodes("shared", [], false, ["team"])).toBe(false);
    expect(isInsideStartNodes("private", [], false, ["team"])).toBe(false);
    expect(isInsideStartNodes(null, [], false, ["team"])).toBe(false);
    expect(isInsideStartNodes(null, [], true, [])).toBe(true);
  });
});

describe("breadcrumb", () => {
  const path = [{ unique: null }, { unique: "shared" }, { unique: "team" }];
  it("starts at the configured start node", () => {
    expect(trimToStartNode(path, "team")).toEqual([{ unique: "team" }]);
    expect(trimToStartNode(path)).toEqual(path);
    expect(trimToStartNode(path, "elsewhere")).toEqual(path);
  });

  it("marks only the folders above the start node", () => {
    const access = (root: boolean, nodes: string[]) => markNoAccess(path, root, nodes).map((item) => item.noAccess);
    expect(access(false, ["team"])).toEqual([true, true, false]);
    expect(access(false, ["shared"])).toEqual([true, false, false]);
    expect(access(true, [])).toEqual([false, false, false]);
  });
});
