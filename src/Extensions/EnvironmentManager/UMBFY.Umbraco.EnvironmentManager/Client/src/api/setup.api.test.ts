import { describe, expect, it, vi } from "vitest";
import { getSetup, nextIncompleteStep, saveSetup, withStepCompleted } from "./setup.api.js";

describe("setup.api", () => {
  it("gets and saves setup state", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => ({
          completedSteps: [],
          updatedUtc: new Date().toISOString(),
          isIncomplete: true,
        }),
      })
      .mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => ({
          completedSteps: ["CurrentEnvironmentIdentified"],
          updatedUtc: new Date().toISOString(),
          isIncomplete: true,
        }),
      });
    vi.stubGlobal("fetch", fetchMock);

    const getConfig = async () => ({ token: async () => "tok" });
    const loaded = await getSetup(getConfig);
    expect(loaded.isIncomplete).toBe(true);

    const saved = await saveSetup(getConfig, ["CurrentEnvironmentIdentified"]);
    expect(saved.completedSteps).toContain("CurrentEnvironmentIdentified");
    expect(fetchMock.mock.calls[1][1]).toMatchObject({ method: "PUT" });
    vi.unstubAllGlobals();
  });

  it("resumes at next incomplete step", () => {
    expect(nextIncompleteStep([])).toBe("CurrentEnvironmentIdentified");
    expect(nextIncompleteStep(["CurrentEnvironmentIdentified", "RemoteAccessConfigured"])).toBe(
      "RemoteRegistered",
    );
    expect(withStepCompleted(["CurrentEnvironmentIdentified"], "RemoteAccessConfigured")).toEqual([
      "CurrentEnvironmentIdentified",
      "RemoteAccessConfigured",
    ]);
  });
});
