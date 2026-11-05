import { HubConnectionState } from "@microsoft/signalr";
import { afterEach, describe, expect, it, vi } from "vitest";
import {
  collaborationRealtimeClient,
  type ResourceActivity,
} from "./collaboration-realtime.client.js";

describe("COL-12 realtime hardening", () => {
  afterEach(async () => {
    await collaborationRealtimeClient.stop();
    collaborationRealtimeClient.resetForTests();
    vi.restoreAllMocks();
  });

  it("remembers resource intent while disconnected for reconnect restore", async () => {
    await collaborationRealtimeClient.setCurrentResource({
      resourceType: "content",
      resourceId: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    });
    expect(collaborationRealtimeClient.currentResourceKey).toBe(
      "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    );

    await collaborationRealtimeClient.setActivity("UnsavedChanges");
    expect(collaborationRealtimeClient.currentResourceActivity).toBe("UnsavedChanges");
  });

  it("preserves resource intent and identity across stop/teardown for retry reclaim", async () => {
    collaborationRealtimeClient.seedCurrentResourceForTests(
      "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "UnsavedChanges",
    );
    collaborationRealtimeClient.setAuthenticatedUserKeyForTests(
      "11111111-2222-3333-4444-555555555555",
    );

    await collaborationRealtimeClient.stop();

    expect(collaborationRealtimeClient.currentResourceKey).toBe(
      "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    );
    expect(collaborationRealtimeClient.currentResourceActivity).toBe("UnsavedChanges");
    expect(collaborationRealtimeClient.authenticatedUserKey).toBe(
      "11111111-2222-3333-4444-555555555555",
    );
  });

  it("seeds authenticated user key from presence snapshot before heartbeat", async () => {
    const invoke = vi.fn(async (method: string) => {
      if (method === "GetPresenceSnapshot") {
        return {
          users: [],
          selfUserKey: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
          serverUtc: new Date().toISOString(),
        };
      }
      if (method === "Heartbeat") {
        // Heartbeat may also carry identity later; snapshot must already have seeded self.
        return {};
      }
      return {};
    });

    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    await collaborationRealtimeClient.onConnectedForTests();

    expect(invoke.mock.calls[0]?.[0]).toBe("GetPresenceSnapshot");
    expect(collaborationRealtimeClient.authenticatedUserKey).toBe(
      "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    );
  });

  it("marks presence hydrated before notifying listeners after snapshot", async () => {
    const hydratedAtNotify: boolean[] = [];
    const unsub = collaborationRealtimeClient.onPresenceUsersChange(() => {
      hydratedAtNotify.push(collaborationRealtimeClient.presenceHydrated);
    });

    const invoke = vi.fn(async (method: string) => {
      if (method === "GetPresenceSnapshot") {
        return { users: [], serverUtc: new Date().toISOString() };
      }
      return {};
    });

    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    await collaborationRealtimeClient.onConnectedForTests();
    unsub();

    expect(collaborationRealtimeClient.presenceHydrated).toBe(true);
    // Last presence notify (from applySnapshot) must already see hydrated=true,
    // otherwise Team Pulse stays on the Connecting loader with no online badge.
    expect(hydratedAtNotify.at(-1)).toBe(true);
  });

  it("notifies presence hydration after snapshot failure so UI leaves Connecting", async () => {
    const hydratedAtNotify: boolean[] = [];
    const unsub = collaborationRealtimeClient.onPresenceUsersChange(() => {
      hydratedAtNotify.push(collaborationRealtimeClient.presenceHydrated);
    });

    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: async () => {
        throw new Error("snapshot failed");
      },
    });

    await collaborationRealtimeClient.onConnectedForTests();
    unsub();

    expect(collaborationRealtimeClient.presenceHydrated).toBe(true);
    expect(hydratedAtNotify.at(-1)).toBe(true);
  });

  it("ignores stale resource responses after newer navigation", async () => {
    let resolveHome: ((value: unknown) => void) | undefined;
    let resolveAbout: ((value: unknown) => void) | undefined;
    const homePromise = new Promise((resolve) => {
      resolveHome = resolve;
    });
    const aboutPromise = new Promise((resolve) => {
      resolveAbout = resolve;
    });

    const invoke = vi.fn((_method: string, request: { resourceId?: string }) => {
      if (request?.resourceId?.startsWith("aaaaaaaa")) {
        return homePromise;
      }
      return aboutPromise;
    });

    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    const home = collaborationRealtimeClient.setCurrentResource({
      resourceType: "content",
      resourceId: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    });
    const about = collaborationRealtimeClient.setCurrentResource({
      resourceType: "content",
      resourceId: "bbbbbbbb-bbbb-cccc-dddd-eeeeeeeeeeee",
    });

    resolveAbout?.({
      accepted: true,
      snapshot: {
        resource: {
          resourceKey: "content:bbbbbbbb-bbbb-cccc-dddd-eeeeeeeeeeee",
          resourceType: "content",
          resourceId: "bbbbbbbb-bbbb-cccc-dddd-eeeeeeeeeeee",
          displayName: "About",
        },
        users: [],
        serverUtc: new Date().toISOString(),
      },
    });
    resolveHome?.({
      accepted: true,
      snapshot: {
        resource: {
          resourceKey: "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
          resourceType: "content",
          resourceId: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
          displayName: "Home",
        },
        users: [],
        serverUtc: new Date().toISOString(),
      },
    });

    await Promise.allSettled([home, about]);

    expect(collaborationRealtimeClient.currentResourceKey).toBe(
      "content:bbbbbbbb-bbbb-cccc-dddd-eeeeeeeeeeee",
    );
    expect(invoke).toHaveBeenCalled();
  });

  it("restores resource and activity after reconnect without no-op on same key", async () => {
    const methods: string[] = [];
    const invoke = vi.fn(async (method: string, payload?: { activity?: string }) => {
      methods.push(method);
      if (method === "SetCurrentResource") {
        return {
          accepted: true,
          snapshot: {
            resource: {
              resourceKey: "content:cccccccc-bbbb-cccc-dddd-eeeeeeeeeeee",
              resourceType: "content",
              resourceId: "cccccccc-bbbb-cccc-dddd-eeeeeeeeeeee",
              displayName: "News",
            },
            users: [],
            serverUtc: new Date().toISOString(),
          },
        };
      }
      if (method === "SetActivity") {
        expect(payload?.activity).toBe("Editing");
        return { accepted: true, changed: true };
      }
      return {};
    });

    collaborationRealtimeClient.seedCurrentResourceForTests(
      "content:cccccccc-bbbb-cccc-dddd-eeeeeeeeeeee",
      "Editing" as ResourceActivity,
    );
    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    await collaborationRealtimeClient.restoreResourceAfterReconnectForTests();

    expect(methods).toEqual(["SetCurrentResource", "SetActivity"]);
    expect(collaborationRealtimeClient.currentResourceKey).toBe(
      "content:cccccccc-bbbb-cccc-dddd-eeeeeeeeeeee",
    );
    expect(collaborationRealtimeClient.currentResourceActivity).toBe("Editing");
  });

  it("repeated reconnect-style force reclaim cycles stay consistent (50)", async () => {
    const invoke = vi.fn(async (method: string) => {
      if (method === "SetCurrentResource") {
        return { accepted: true };
      }
      if (method === "SetActivity") {
        return { accepted: true, changed: true };
      }
      return {};
    });

    collaborationRealtimeClient.seedCurrentResourceForTests(
      "content:dddddddd-bbbb-cccc-dddd-eeeeeeeeeeee",
      "UnsavedChanges",
    );
    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    for (let i = 0; i < 50; i++) {
      await collaborationRealtimeClient.restoreResourceAfterReconnectForTests();
    }

    expect(collaborationRealtimeClient.currentResourceKey).toBe(
      "content:dddddddd-bbbb-cccc-dddd-eeeeeeeeeeee",
    );
    expect(collaborationRealtimeClient.currentResourceActivity).toBe("UnsavedChanges");
    expect(invoke.mock.calls.filter((c) => c[0] === "SetCurrentResource")).toHaveLength(50);
    expect(invoke.mock.calls.filter((c) => c[0] === "SetActivity")).toHaveLength(50);
    expect(collaborationRealtimeClient.isHeartbeatRunning).toBe(false);
  });

  it("coalesces rapid SetActivity calls into one hub invoke (latest wins)", async () => {
    vi.useFakeTimers();
    const invoke = vi.fn(async (method: string, payload?: { activity?: string }) => {
      if (method === "SetActivity") {
        return { accepted: true, changed: true, activity: payload?.activity };
      }
      return {};
    });

    collaborationRealtimeClient.seedCurrentResourceForTests(
      "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "Viewing" as ResourceActivity,
    );
    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    const first = collaborationRealtimeClient.setActivity("Editing");
    const second = collaborationRealtimeClient.setActivity("UnsavedChanges");
    await vi.advanceTimersByTimeAsync(100);
    await Promise.all([first, second]);

    expect(invoke).toHaveBeenCalledTimes(1);
    expect(invoke.mock.calls[0]?.[1]).toEqual({ activity: "UnsavedChanges" });
    expect(collaborationRealtimeClient.currentResourceActivity).toBe("UnsavedChanges");
    vi.useRealTimers();
  });

  it("suppresses identical SetActivity without hub invoke", async () => {
    const invoke = vi.fn(async () => ({ accepted: true, changed: false }));

    collaborationRealtimeClient.seedCurrentResourceForTests(
      "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      "Editing" as ResourceActivity,
    );
    collaborationRealtimeClient.attachConnectionForTests({
      state: HubConnectionState.Connected,
      invoke: invoke as (...args: unknown[]) => Promise<unknown>,
    });

    await collaborationRealtimeClient.setActivity("Editing");
    expect(invoke).not.toHaveBeenCalled();
  });
});
