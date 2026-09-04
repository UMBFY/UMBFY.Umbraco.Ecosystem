import { afterEach, describe, expect, it, vi } from "vitest";
import {
  contentGuardRealtimeClient,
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
});
