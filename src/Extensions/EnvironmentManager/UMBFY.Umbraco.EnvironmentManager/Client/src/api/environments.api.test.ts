import { describe, expect, it } from "vitest";
import { fetchEnvironments, fetchSafetyStatus } from "./environments.api.js";

describe("environments.api", () => {
  it("requests the environments list under the management API route", async () => {
    const calls: string[] = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = (async (input: RequestInfo | URL) => {
      calls.push(String(input));
      return new Response(JSON.stringify({ items: [], total: 0 }), { status: 200 });
    }) as typeof fetch;

    try {
      await fetchEnvironments(async () => ({
        base: "https://example.test",
        token: async () => "token",
        credentials: "include",
      }));
      expect(calls[0]).toContain("/umbraco/management/api/v1.0/umbfy/environment-manager/environments");
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it("requests safety status under the management API route", async () => {
    const calls: string[] = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = (async (input: RequestInfo | URL) => {
      calls.push(String(input));
      return new Response(
        JSON.stringify({
          remoteMutationEnabled: false,
          denialReason: "denied",
          pipeline: "Compare → Plan → Approve → Execute → Verify",
        }),
        { status: 200 },
      );
    }) as typeof fetch;

    try {
      const result = await fetchSafetyStatus(async () => ({
        base: "https://example.test",
        token: async () => "token",
        credentials: "include",
      }));
      expect(calls[0]).toContain("/umbraco/management/api/v1.0/umbfy/environment-manager/safety");
      expect(result.remoteMutationEnabled).toBe(false);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});
