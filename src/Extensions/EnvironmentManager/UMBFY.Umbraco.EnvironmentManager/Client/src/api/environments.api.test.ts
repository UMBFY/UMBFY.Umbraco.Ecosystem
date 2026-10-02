import { describe, expect, it, vi } from "vitest";
import {
  createEnvironment,
  describeConnectionStatus,
  fetchEnvironments,
  testConnection,
} from "./environments.api.js";

describe("environments.api", () => {
  it("fetches environments list", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({ items: [], total: 0 }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const result = await fetchEnvironments(async () => ({
      base: "https://host",
      token: async () => "tok",
    }));

    expect(result.total).toBe(0);
    expect(fetchMock).toHaveBeenCalledWith(
      "https://host/umbraco/management/api/v1.0/umbfy/environment-manager/environments",
      expect.objectContaining({ credentials: "include" }),
    );
    vi.unstubAllGlobals();
  });

  it("posts create environment payload", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 201,
      json: async () => ({
        id: "11111111-1111-1111-1111-111111111111",
        name: "Staging",
        type: "Staging",
        isEnabled: true,
        isProduction: false,
        authenticationType: "ApiKey",
        hasCredential: true,
        connectionStatus: "Unknown",
        discoveredCapabilities: [],
        createdUtc: new Date().toISOString(),
        updatedUtc: new Date().toISOString(),
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    await createEnvironment(
      async () => ({ token: async () => "tok" }),
      {
        name: "Staging",
        type: "Staging",
        endpoint: "https://staging.example",
        isEnabled: true,
        authenticationType: "ApiKey",
        apiKey: "secret",
      },
    );

    expect(fetchMock).toHaveBeenCalledWith(
      "/umbraco/management/api/v1.0/umbfy/environment-manager/environments",
      expect.objectContaining({ method: "POST" }),
    );
    vi.unstubAllGlobals();
  });

  it("posts test-connection", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        status: "Healthy",
        detail: "ok",
        healthChecks: [],
        capabilities: ["Health"],
        checkedUtc: new Date().toISOString(),
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const probe = await testConnection(
      async () => ({ token: async () => "tok" }),
      "11111111-1111-1111-1111-111111111111",
    );

    expect(probe.status).toBe("Healthy");
    expect(describeConnectionStatus("IdentityMismatch")).toBe("Identity mismatch");
    expect(describeConnectionStatus("Unauthorized")).toBe("Unauthorized");
    expect(describeConnectionStatus("Unavailable")).toBe("Unavailable");
    vi.unstubAllGlobals();
  });
});
