import { describe, expect, it, vi } from "vitest";
import { fetchInqivoStatus, statusErrorKind } from "./inqivo-status.js";
import { INQIVO_PACKAGE_ID, INQIVO_STATUS_PATH } from "../constants.js";

const config = { base: "https://example.test/", token: async () => "test-token" };
const status = { packageId: INQIVO_PACKAGE_ID, name: "Inqivo", version: "0.1.0-alpha.1", state: "foundation" };

describe("Inqivo status", () => {
  it("uses the authenticated native management route and does not cache results", async () => {
    const fetchImpl = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify(status), { status: 200 }));
    const signal = new AbortController().signal;
    expect(await fetchInqivoStatus(config, signal, fetchImpl)).toEqual(status);
    expect(fetchImpl).toHaveBeenCalledWith("https://example.test" + INQIVO_STATUS_PATH, {
      method: "GET", credentials: "include", headers: { Accept: "application/json", Authorization: "Bearer test-token" },
      signal, cache: "no-store",
    });
  });

  it.each([[401, "unauthorized"], [403, "forbidden"], [500, "failed"]])(
    "maps HTTP %s to a safe error kind",
    async (code, kind) => {
      const fetchImpl = vi.fn<typeof fetch>().mockResolvedValue(new Response("sensitive server error", { status: Number(code) }));
      const result = await fetchInqivoStatus(config, new AbortController().signal, fetchImpl).catch((e: unknown) => e);
      expect(statusErrorKind(result)).toBe(kind);
      expect(String(result)).not.toContain("sensitive server error");
    },
  );

  it("does not request metadata without a token", async () => {
    const fetchImpl = vi.fn<typeof fetch>();
    await expect(fetchInqivoStatus({ token: async () => undefined }, new AbortController().signal, fetchImpl))
      .rejects.toMatchObject({ kind: "unauthorized" });
    expect(fetchImpl).not.toHaveBeenCalled();
  });

  it("rejects an unexpected metadata response", async () => {
    const fetchImpl = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify({ ...status, state: "ready" })));
    await expect(fetchInqivoStatus(config, new AbortController().signal, fetchImpl)).rejects.toMatchObject({ kind: "failed" });
  });

  it("does not start a stale cancelled request", async () => {
    const request = new AbortController();
    request.abort();
    const fetchImpl = vi.fn<typeof fetch>();
    await expect(fetchInqivoStatus(config, request.signal, fetchImpl)).rejects.toMatchObject({ name: "AbortError" });
    expect(fetchImpl).not.toHaveBeenCalled();
  });
});
