import { describe, expect, it, vi } from "vitest";
import {
  fetchLocalSettings,
  isPinnedByConfiguration,
  saveLocalSettings,
  settingFor,
  type LocalSettingsDto,
} from "./settings.api.js";
import { EnvironmentManagerApiError } from "./request.js";

const settings: LocalSettingsDto = {
  localIdentity: "ACME-PROD",
  localEnvironmentType: "Production",
  allowHttpForLocalhost: true,
  allowPrivateNetworkEndpoints: false,
  connectionTimeoutSeconds: 15,
  snapshotRetentionCount: 20,
  requireConfirmedClusterTopologyForMutation: true,
  suggestedIdentity: "ACME-WEB-PRODUCTION",
  environmentTypes: ["Local", "Staging", "Production"],
  hasInboundKey: true,
  settings: [
    { key: "LocalIdentity", value: "ACME-PROD", source: "Database", sourceLabel: "backoffice", isEditable: true },
    {
      key: "ConnectionTimeoutSeconds",
      value: 15,
      source: "Configuration",
      sourceLabel: "appsettings / environment",
      isEditable: false,
    },
  ],
};

const getConfig = async () => ({ token: async () => "tok" });

describe("settings.api", () => {
  it("loads effective settings", async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, json: async () => settings });
    vi.stubGlobal("fetch", fetchMock);

    const loaded = await fetchLocalSettings(getConfig);

    expect(loaded.localIdentity).toBe("ACME-PROD");
    expect(fetchMock.mock.calls[0][0]).toContain("/umbfy/environment-manager/settings");
    vi.unstubAllGlobals();
  });

  it("sends only the submitted members", async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, json: async () => settings });
    vi.stubGlobal("fetch", fetchMock);

    await saveLocalSettings(getConfig, { localIdentity: "ACME-STAGING" });

    const init = fetchMock.mock.calls[0][1];
    expect(init.method).toBe("PUT");
    expect(JSON.parse(init.body)).toEqual({ localIdentity: "ACME-STAGING" });
    vi.unstubAllGlobals();
  });

  it("surfaces the server's error code and message", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: false,
        status: 400,
        json: async () => ({
          errorCode: "SettingPinnedByConfiguration",
          message: "'LocalIdentity' is set in configuration.",
        }),
      }),
    );

    await expect(saveLocalSettings(getConfig, { localIdentity: "X" })).rejects.toMatchObject({
      errorCode: "SettingPinnedByConfiguration",
      message: "'LocalIdentity' is set in configuration.",
      status: 400,
    });
    vi.unstubAllGlobals();
  });

  it("explains a 403 even when the body carries no message", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: false,
        status: 403,
        json: async () => {
          throw new Error("no body");
        },
      }),
    );

    const error = await saveLocalSettings(getConfig, { localIdentity: "X" }).catch((e) => e);

    expect(error).toBeInstanceOf(EnvironmentManagerApiError);
    expect(error.message).toContain("administrator");
    vi.unstubAllGlobals();
  });

  it("reports which fields configuration pins", () => {
    expect(isPinnedByConfiguration(settings, "ConnectionTimeoutSeconds")).toBe(true);
    expect(isPinnedByConfiguration(settings, "LocalIdentity")).toBe(false);
    expect(isPinnedByConfiguration(settings, "Unknown")).toBe(false);
    expect(settingFor(settings, "LocalIdentity")?.sourceLabel).toBe("backoffice");
  });
});
