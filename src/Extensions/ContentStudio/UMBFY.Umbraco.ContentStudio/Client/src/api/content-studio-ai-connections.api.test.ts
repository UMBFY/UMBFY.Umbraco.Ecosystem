import { describe, expect, it, vi } from "vitest";
import {
  createAiConnection,
  fetchAiConnections,
  fetchAiConsentPolicy,
  fetchAiKeyRingHealth,
  replaceAiCredential,
} from "./content-studio-ai-connections.api.js";

describe("content-studio-ai-connections.api", () => {
  it("lists connections without reading secrets", async () => {
    const body = [
      {
        id: "11111111-1111-1111-1111-111111111111",
        providerId: "umbfy.contentstudio.ai.fake",
        providerInstalled: true,
        displayName: "Fake",
        enabled: true,
        endpointHost: "example.test",
        endpointBaseUrl: "https://example.test/v1",
        modelId: "demo",
        authenticationMode: "ApiKeyHeader",
        settings: { region: "eu" },
        credentialState: "Configured",
        status: "Available",
        siteScopeKey: "00000000-0000-0000-0000-000000000000",
        revision: 1,
        createdUtc: "2026-12-04T00:00:00Z",
        createdBy: "00000000-0000-0000-0000-000000000001",
        updatedUtc: "2026-12-04T00:00:00Z",
        updatedBy: "00000000-0000-0000-0000-000000000001",
      },
    ];
    const fetchImpl = vi.fn(async () => new Response(JSON.stringify(body), { status: 200 }));
    const result = await fetchAiConnections(
      async () => ({ token: async () => "t" }),
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(result).toHaveLength(1);
    expect(JSON.stringify(result)).not.toMatch(/sk-live|sk-test|Bearer\s+\w+/i);
    expect(JSON.stringify(result)).not.toContain("test-only-not-a-real-key");
    expect(result[0]?.credentialState).toBe("Configured");
    expect(result[0]).not.toHaveProperty("secret");
    expect(result[0]).not.toHaveProperty("protectedPayload");
  });

  it("posts write-only secret on create and never expects it in the response", async () => {
    const responseBody = {
      id: "22222222-2222-2222-2222-222222222222",
      providerId: "umbfy.contentstudio.ai.fake",
      providerInstalled: true,
      displayName: "Created",
      enabled: true,
      endpointHost: "example.test",
      endpointBaseUrl: "https://example.test/v1",
      modelId: "",
      authenticationMode: "ApiKeyHeader",
      settings: {},
      credentialState: "Configured",
      status: "Available",
      siteScopeKey: "00000000-0000-0000-0000-000000000000",
      revision: 1,
      createdUtc: "2026-12-04T00:00:00Z",
      createdBy: "00000000-0000-0000-0000-000000000001",
      updatedUtc: "2026-12-04T00:00:00Z",
      updatedBy: "00000000-0000-0000-0000-000000000001",
    };
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      const sent = JSON.parse(String(init?.body));
      expect(sent.secret).toBe("test-only-not-a-real-key");
      return new Response(JSON.stringify(responseBody), { status: 201 });
    });
    const created = await createAiConnection(
      async () => ({ token: async () => "t" }),
      {
        providerId: "umbfy.contentstudio.ai.fake",
        displayName: "Created",
        endpointBaseUrl: "https://example.test/v1",
        authenticationMode: "ApiKeyHeader",
        secret: "test-only-not-a-real-key",
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(created.credentialState).toBe("Configured");
    expect(JSON.stringify(created)).not.toContain("test-only-not-a-real-key");
  });

  it("replaces credentials through a write-only request", async () => {
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      expect(init?.method).toBe("PUT");
      const sent = JSON.parse(String(init?.body));
      expect(sent.secret).toBe("replacement-not-real");
      expect(sent.expectedRevision).toBe(2);
      return new Response(
        JSON.stringify({
          id: "22222222-2222-2222-2222-222222222222",
          providerId: "umbfy.contentstudio.ai.fake",
          providerInstalled: true,
          displayName: "Created",
          enabled: true,
          endpointHost: "example.test",
          endpointBaseUrl: "https://example.test/v1",
          modelId: "",
          authenticationMode: "ApiKeyHeader",
          settings: {},
          credentialState: "Configured",
          status: "Available",
          siteScopeKey: "00000000-0000-0000-0000-000000000000",
          revision: 3,
          createdUtc: "2026-12-04T00:00:00Z",
          createdBy: "00000000-0000-0000-0000-000000000001",
          updatedUtc: "2026-12-04T00:00:00Z",
          updatedBy: "00000000-0000-0000-0000-000000000001",
        }),
        { status: 200 },
      );
    });
    const updated = await replaceAiCredential(
      async () => ({ token: async () => "t" }),
      "22222222-2222-2222-2222-222222222222",
      { secret: "replacement-not-real", expectedRevision: 2 },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(updated.revision).toBe(3);
    expect(JSON.stringify(updated)).not.toContain("replacement-not-real");
  });

  it("loads key-ring health and consent policy", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      if (String(url).endsWith("/key-ring")) {
        return new Response(
          JSON.stringify({
            state: "Healthy",
            message: "ok",
            credentialOperationsAllowed: true,
            checkedUtc: "2026-12-04T00:00:00Z",
          }),
          { status: 200 },
        );
      }
      return new Response(
        JSON.stringify({
          policyVersion: "content-studio-transmission-consent-v1",
          title: "Allow Content Studio to send selected content to this AI provider",
          paragraphs: ["p1"],
          acknowledgement: "ack",
          dataCategories: [{ id: "mapped-text-fields", label: "Mapped" }],
          neverSent: ["Credentials and API keys"],
        }),
        { status: 200 },
      );
    });
    const keyRing = await fetchAiKeyRingHealth(
      async () => ({ token: async () => "t" }),
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    const policy = await fetchAiConsentPolicy(
      async () => ({ token: async () => "t" }),
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(keyRing.credentialOperationsAllowed).toBe(true);
    expect(policy.policyVersion).toBe("content-studio-transmission-consent-v1");
  });
});
