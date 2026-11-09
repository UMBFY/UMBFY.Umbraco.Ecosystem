import { describe, expect, it } from "vitest";
import type { MediaIndexHealthDto } from "../api/media-order-api.js";
import { barWidth, formatRelative, summariseIndexHealth } from "./index-health.model.js";

const base: MediaIndexHealthDto = {
  enabled: true,
  rebuildState: "Complete",
  processed: 0,
  total: 0,
  files: 10,
  folders: 2,
  hashPending: 0,
  failed: 0,
  withoutPath: 0,
  isComplete: true,
};

describe("summariseIndexHealth", () => {
  it("reports a healthy index", () => {
    expect(summariseIndexHealth(base).tone).toBe("positive");
  });

  it("shows progress while running", () => {
    const summary = summariseIndexHealth({ ...base, rebuildState: "Running", processed: 250, total: 1000 });
    expect(summary.progress).toBe(25);
    expect(summary.text).toContain("250 of 1,000");
  });

  it("prioritises failures over pending fingerprints", () => {
    expect(summariseIndexHealth({ ...base, failed: 3, hashPending: 5 }).tone).toBe("danger");
    expect(summariseIndexHealth({ ...base, hashPending: 5 }).tone).toBe("warning");
  });

  it("explains a disabled index and a missing status", () => {
    expect(summariseIndexHealth({ ...base, enabled: false }).title).toContain("off");
    expect(summariseIndexHealth(undefined).tone).toBe("default");
  });
});

describe("helpers", () => {
  it("formats relative times", () => {
    const now = new Date("2026-11-08T12:00:00Z");
    expect(formatRelative("2026-11-08T11:59:30Z", now)).toBe("just now");
    expect(formatRelative("2026-11-08T11:30:00Z", now)).toBe("30 min ago");
    expect(formatRelative(null, now)).toBe("never");
  });

  it("scales bars", () => {
    expect(barWidth(50, 100)).toBe(50);
    expect(barWidth(1, 10000)).toBe(2);
    expect(barWidth(0, 100)).toBe(0);
  });
});
