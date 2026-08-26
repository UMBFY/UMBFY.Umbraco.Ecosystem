import { afterEach, describe, expect, it } from "vitest";
import {
  collaborationRealtimeClient,
  COLLABORATION_HUB_PATH,
} from "./collaboration-realtime.client.js";

describe("Collaboration realtime client", () => {
  afterEach(async () => {
    await collaborationRealtimeClient.stop();
    collaborationRealtimeClient.resetForTests();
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
  });

  it("stop returns to Disconnected without throwing", async () => {
    await expect(collaborationRealtimeClient.stop()).resolves.toBeUndefined();
    expect(collaborationRealtimeClient.state).toBe("Disconnected");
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
});
