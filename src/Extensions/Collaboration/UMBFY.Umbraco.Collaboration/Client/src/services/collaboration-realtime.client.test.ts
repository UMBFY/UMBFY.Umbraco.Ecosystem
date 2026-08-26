import { afterEach, describe, expect, it, vi } from "vitest";
import {
  collaborationRealtimeClient,
  COLLABORATION_HUB_PATH,
  PRESENCE_HEARTBEAT_INTERVAL_MS,
} from "./collaboration-realtime.client.js";

describe("Collaboration realtime client", () => {
  afterEach(async () => {
    await collaborationRealtimeClient.stop();
    collaborationRealtimeClient.resetForTests();
    vi.useRealTimers();
  });

  it("exposes the Collaboration hub path", () => {
    expect(COLLABORATION_HUB_PATH).toBe("/umbraco/collaborationHub");
  });

  it("starts disconnected and notifies listeners", () => {
    const states: string[] = [];
    const unsubscribe = collaborationRealtimeClient.onStateChange((state) => {
      states.push(state);
    });

    expect(collaborationRealtimeClient.state).toBe("Disconnected");
    expect(states).toEqual(["Disconnected"]);
    unsubscribe();
  });

  it("notifies presence listeners with an empty list initially", () => {
    const snapshots: number[] = [];
    const unsubscribe = collaborationRealtimeClient.onPresenceUsersChange((users) => {
      snapshots.push(users.length);
    });

    expect(collaborationRealtimeClient.onlineUserCount).toBe(0);
    expect(snapshots).toEqual([0]);
    unsubscribe();
  });

  it("deduplicates concurrent start attempts against an unreachable hub", async () => {
    const first = collaborationRealtimeClient.start({
      serverUrl: "https://127.0.0.1:9",
      accessTokenFactory: () => "token",
    });
    const second = collaborationRealtimeClient.start({
      serverUrl: "https://127.0.0.1:9",
      accessTokenFactory: () => "token",
    });

    const results = await Promise.allSettled([first, second]);
    expect(results).toHaveLength(2);
    expect(collaborationRealtimeClient.state).toBe("Disconnected");
    expect(collaborationRealtimeClient.isHeartbeatRunning).toBe(false);
  });

  it("stop returns to Disconnected without throwing and clears heartbeat", async () => {
    await expect(collaborationRealtimeClient.stop()).resolves.toBeUndefined();
    expect(collaborationRealtimeClient.state).toBe("Disconnected");
    expect(collaborationRealtimeClient.isHeartbeatRunning).toBe(false);
  });

  it("dispose prevents further starts", async () => {
    await collaborationRealtimeClient.dispose();
    await expect(
      collaborationRealtimeClient.start({
        serverUrl: "https://example.test",
        accessTokenFactory: () => "token",
      }),
    ).rejects.toThrow(/disposed/i);
  });

  it("exposes a bounded heartbeat interval constant", () => {
    expect(PRESENCE_HEARTBEAT_INTERVAL_MS).toBe(20_000);
  });
});
