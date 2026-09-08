import { afterEach, describe, expect, it, vi } from "vitest";
import {
  contentGuardRealtimeClient,
  parseContentGuardChangedEvent,
  normalizeKind,
  type ContentGuardChangedEvent,
} from "./content-guard-realtime.client.js";

describe("Content Guard realtime invalidation", () => {
  afterEach(() => {
    contentGuardRealtimeClient.resetForTests();
    vi.useRealTimers();
  });

  it("debounces duplicate invalidations into one listener call", async () => {
    vi.useFakeTimers();
    const listener = vi.fn();
    contentGuardRealtimeClient.onInvalidationDebounced(listener, 250);

    const base: ContentGuardChangedEvent = {
      eventId: "1",
      kind: "DependencyChanged",
      timestamp: new Date().toISOString(),
    };
    contentGuardRealtimeClient.emitForTests({ ...base, eventId: "1" });
    contentGuardRealtimeClient.emitForTests({ ...base, eventId: "2" });
    contentGuardRealtimeClient.emitForTests({ ...base, eventId: "3" });

    expect(listener).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(250);
    expect(listener).toHaveBeenCalledTimes(1);
    expect(listener.mock.calls[0]?.[0].eventId).toBe("3");
  });

  it("payload stays coarse (no display names)", () => {
    const listener = vi.fn();
    contentGuardRealtimeClient.onInvalidation(listener);
    contentGuardRealtimeClient.emitForTests({
      eventId: "abc",
      kind: "IndexReady",
      sourceKey: "11111111-1111-1111-1111-111111111111",
      timestamp: new Date().toISOString(),
    });
    const evt = listener.mock.calls[0]?.[0] as ContentGuardChangedEvent;
    expect(evt.eventId).toBe("abc");
    expect(JSON.stringify(evt)).not.toMatch(/displayName|@|propertyValue/i);
  });

  it("never throws on malformed or null hub payloads", () => {
    const listener = vi.fn();
    contentGuardRealtimeClient.onInvalidation(listener);
    expect(() => contentGuardRealtimeClient.emitForTests(null)).not.toThrow();
    expect(() => contentGuardRealtimeClient.emitForTests(undefined)).not.toThrow();
    expect(() => contentGuardRealtimeClient.emitForTests("nope")).not.toThrow();
    expect(() => contentGuardRealtimeClient.emitForTests(42)).not.toThrow();
    expect(listener).not.toHaveBeenCalled();
  });

  it("accepts PascalCase payloads and numeric kind ordinals", () => {
    const listener = vi.fn();
    contentGuardRealtimeClient.onInvalidation(listener);
    contentGuardRealtimeClient.emitForTests({
      EventId: "pascal",
      Kind: 5,
      Timestamp: "2026-01-01T00:00:00Z",
    });
    expect(listener).toHaveBeenCalledTimes(1);
    expect(listener.mock.calls[0]?.[0].kind).toBe("IndexReady");
    expect(listener.mock.calls[0]?.[0].eventId).toBe("pascal");
  });

  it("parses IndexProgress hints without requiring optional index fields", () => {
    const evt = parseContentGuardChangedEvent({
      eventId: "p1",
      kind: "IndexProgress",
      timestamp: "2026-01-01T00:00:00Z",
      index: { processedSources: 8 },
    });
    expect(evt?.kind).toBe("IndexProgress");
    expect(evt?.index?.processedSources).toBe(8);
    expect(evt?.index?.totalSources).toBeUndefined();
  });

  it("maps unknown kinds to HealthInvalidated", () => {
    expect(normalizeKind("TotallyUnknown")).toBe("HealthInvalidated");
    expect(normalizeKind(999)).toBe("HealthInvalidated");
  });

  it("isolates listener exceptions so other listeners still run", () => {
    const bad = vi.fn(() => {
      throw new Error("boom");
    });
    const good = vi.fn();
    contentGuardRealtimeClient.onInvalidation(bad);
    contentGuardRealtimeClient.onInvalidation(good);
    expect(() =>
      contentGuardRealtimeClient.emitForTests({
        eventId: "x",
        kind: "IndexReady",
        timestamp: new Date().toISOString(),
      }),
    ).not.toThrow();
    expect(good).toHaveBeenCalledTimes(1);
  });

  it.each([
    "IndexInitializing",
    "IndexRebuilding",
    "IndexProgress",
    "IndexReady",
    "IndexFailed",
    "HealthInvalidated",
  ] as const)("accepts lifecycle kind %s without throwing", (kind) => {
    const listener = vi.fn();
    contentGuardRealtimeClient.onInvalidation(listener);
    expect(() =>
      contentGuardRealtimeClient.emitForTests({
        eventId: `evt-${kind}`,
        kind,
        timestamp: "2026-01-01T00:00:00Z",
      }),
    ).not.toThrow();
    expect(listener).toHaveBeenCalledTimes(1);
    expect(listener.mock.calls[0]?.[0].kind).toBe(kind);
  });

  it("tolerates missing optional index metadata on progress events", () => {
    const listener = vi.fn();
    contentGuardRealtimeClient.onInvalidation(listener);
    expect(() =>
      contentGuardRealtimeClient.emitForTests({
        eventId: "bare-progress",
        kind: "IndexProgress",
        timestamp: "2026-01-01T00:00:00Z",
      }),
    ).not.toThrow();
    expect(listener.mock.calls[0]?.[0].index).toBeUndefined();
  });
});
