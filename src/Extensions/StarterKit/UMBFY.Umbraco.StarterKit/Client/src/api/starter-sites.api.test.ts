import { afterEach, describe, expect, it, vi } from "vitest";
import { describeSchemaStatus, runSchemaUpgrade, splitList, type SchemaUpgradeStatus } from "./starter-sites.api.js";

describe("splitList", () => {
  it("splits domains on commas, spaces, semicolons and new lines", () => {
    expect(splitList("example.com, www.example.com;staging.example.com\nfoo.test")).toEqual([
      "example.com",
      "www.example.com",
      "staging.example.com",
      "foo.test",
    ]);
  });

  it("returns an empty list for blank input", () => {
    expect(splitList("   ")).toEqual([]);
  });
});

describe("describeSchemaStatus", () => {
  const current: SchemaUpgradeStatus = {
    packageVersion: "0.25.0",
    expectedStamp: "v4|v13",
    storedStamp: "v4|v13",
    upToDate: true,
    websiteSettingsComplete: true,
    configurationFoldersComplete: true,
    autoInstall: true,
    serverRole: "Single",
    canRunHere: true,
    lastRun: null,
  };

  it("reports an up-to-date installation", () => {
    const h = describeSchemaStatus(current);
    expect(h.tone).toBe("positive");
    expect(h.headline).toContain("0.25.0");
    expect(h.advice).toEqual([]);
  });

  it("explains an old structure, and why it was not upgraded", () => {
    const h = describeSchemaStatus({ ...current, storedStamp: "v4|v12", upToDate: false, autoInstall: false, canRunHere: false, serverRole: "Subscriber" });
    expect(h.tone).toBe("warning");
    expect(h.advice[0]).toContain("v4|v12");
    expect(h.advice.join(" ")).toContain("AutoInstallComponentSchema");
    expect(h.advice.join(" ")).toContain("scheduling server");
  });

  it("flags unfinished folders and a failed run", () => {
    const h = describeSchemaStatus({
      ...current,
      configurationFoldersComplete: false,
      lastRun: { at: "2026-10-11T10:00:00Z", success: false, stamp: "v4|v13", changes: 0, notes: ["x"] },
    });
    expect(h.tone).toBe("danger");
    expect(h.advice[0]).toContain("Navigation and Designs");
  });

  it("flags headers and footers not yet moved into nodes (SK-08.10), and accepts servers that do not report it", () => {
    const h = describeSchemaStatus({ ...current, headerFooterNodesComplete: false });
    expect(h.tone).toBe("warning");
    expect(h.advice[0]).toContain("Header and Footer nodes");
    expect(describeSchemaStatus({ ...current, headerFooterNodesComplete: true }).tone).toBe("positive");
  });
});

describe("runSchemaUpgrade", () => {
  afterEach(() => vi.unstubAllGlobals());
  const config = async () => ({ base: "http://localhost", token: async () => "t", credentials: "same-origin" as const });

  it("returns the server's notes when the upgrade fails", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => new Response(JSON.stringify({ at: "x", success: false, stamp: "s", changes: 1, notes: ["retire-kept:a"] }), { status: 400, headers: { "Content-Type": "application/json" } })));
    const run = await runSchemaUpgrade(config as never);
    expect(run.success).toBe(false);
    expect(run.notes).toEqual(["retire-kept:a"]);
  });

  it("explains a 403", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => new Response("", { status: 403 })));
    const run = await runSchemaUpgrade(config as never);
    expect(run.notes[0]).toContain("Only administrators");
  });
});
