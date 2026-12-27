import { describe, expect, it, vi } from "vitest";
import { issuePairingCode, looksLikePairingCode, redeemPairingCode } from "./pairing.api.js";

const getConfig = async () => ({ token: async () => "tok" });

describe("pairing.api", () => {
  it("issues a code for this environment", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        code: "UMBFY-EM1.abc",
        identity: "ACME-STAGING",
        environmentType: "Staging",
        baseUrl: "https://staging.example.com",
        expiresUtc: new Date().toISOString(),
        credentialReference: "envcred:x",
        warnings: [],
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const issued = await issuePairingCode(getConfig, { lifetimeMinutes: 30 });

    expect(issued.code).toBe("UMBFY-EM1.abc");
    expect(fetchMock.mock.calls[0][0]).toContain("/pairing/code");
    expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toEqual({ lifetimeMinutes: 30 });
    vi.unstubAllGlobals();
  });

  it("redeems a code and asks for routes", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        environment: { id: "env-1", name: "Staging" },
        probe: { status: "Healthy", detail: "ok" },
        replacedExisting: false,
        routeIds: ["route-1"],
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const result = await redeemPairingCode(getConfig, { code: "UMBFY-EM1.abc", createRouteFromLocal: true });

    expect(result.routeIds).toEqual(["route-1"]);
    expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toMatchObject({ createRouteFromLocal: true });
    vi.unstubAllGlobals();
  });

  it("reports an expired code with the server's reason", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: false,
        status: 400,
        json: async () => ({ errorCode: "PairingCodeExpired", message: "This pairing code expired." }),
      }),
    );

    await expect(redeemPairingCode(getConfig, { code: "UMBFY-EM1.old" })).rejects.toMatchObject({
      errorCode: "PairingCodeExpired",
    });
    vi.unstubAllGlobals();
  });

  it("catches an obvious mis-paste before a round trip", () => {
    expect(looksLikePairingCode("UMBFY-EM1.abc")).toBe(true);
    expect(looksLikePairingCode("  umbfy-em1.abc  ")).toBe(true);
    expect(looksLikePairingCode("https://staging.example.com")).toBe(false);
    expect(looksLikePairingCode("")).toBe(false);
  });
});
