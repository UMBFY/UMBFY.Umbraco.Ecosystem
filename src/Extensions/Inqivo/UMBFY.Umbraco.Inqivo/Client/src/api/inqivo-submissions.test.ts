import { describe, expect, it, vi } from "vitest";
import { InqivoSubmissionsApi, inboxError, exportError, EXPORT_MAX_BYTES } from "./inqivo-submissions.js";
const config = { base: "https://example.test/", token: async () => "fixture-token" };
const signal = new AbortController().signal;
describe("Inqivo submissions inbox API", () => {
  it("uses scoped paginated GETs, encoded selectors, bearer and no-store", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response(JSON.stringify({ total: 0, items: [] })));
    const api = new InqivoSubmissionsApi(config, fetcher);
    await api.sites(1, 100, signal);
    await api.list("root/key", 2, 20, { formId: "form/id", from: "2026-12-01", before: "2027-01-01" }, signal);
    await api.detail("root/key", "submission/id", signal);
    expect(fetcher).toHaveBeenNthCalledWith(1, expect.stringContaining("/submissions/sites?page=1&pageSize=100"),
      expect.objectContaining({ method: "GET", cache: "no-store", signal, headers: { Accept: "application/json", Authorization: "Bearer fixture-token" } }));
    expect(fetcher).toHaveBeenNthCalledWith(2, expect.stringContaining("/submissions/root%2Fkey?page=2&pageSize=20&formId=form%2Fid&from=2026-12-01&before=2027-01-01"),
      expect.objectContaining({ cache: "no-store" }));
    expect(fetcher).toHaveBeenNthCalledWith(3, expect.stringContaining("/submissions/root%2Fkey/submission%2Fid"),
      expect.objectContaining({ cache: "no-store" }));
  });
  it("downloads only the selected form with UTC filters and an authenticated no-store request", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response("header\r\n", { headers: { "Content-Type": "text/csv; charset=utf-8" } }));
    const api = new InqivoSubmissionsApi(config, fetcher);
    const blob = await api.exportCsv("root/key", { formId: "form/id", from: "2026-12-01", before: "2027-01-01" }, signal);
    const text = await new Promise<string>((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(String(reader.result));
      reader.onerror = () => reject(reader.error);
      reader.readAsText(blob);
    });
    expect(text).toBe("header\r\n");
    expect(fetcher).toHaveBeenCalledWith(expect.stringContaining("/submissions/root%2Fkey/export?formId=form%2Fid&from=2026-12-01&before=2027-01-01"),
      expect.objectContaining({ method: "GET", cache: "no-store", signal, headers: { Accept: "text/csv", Authorization: "Bearer fixture-token" } }));
    await expect(api.exportCsv("root", { formId: "", from: "", before: "" }, signal)).rejects.toMatchObject({ kind: "invalid" });
    expect(fetcher).toHaveBeenCalledTimes(1);
  });
  it("fails closed for denied, non-CSV or oversized downloads", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValueOnce(new Response("private diagnostic", { status: 403 }))
      .mockResolvedValueOnce(new Response("private diagnostic", { headers: { "Content-Type": "application/json" } }))
      .mockResolvedValueOnce(new Response("too large", { status: 413 }))
      .mockResolvedValueOnce(new Response(new Uint8Array(EXPORT_MAX_BYTES + 1), { headers: { "Content-Type": "text/csv" } }));
    const api = new InqivoSubmissionsApi(config, fetcher);
    const filters = { formId: "form", from: "", before: "" };
    const denied = await api.exportCsv("root", filters, signal).catch((value: unknown) => value);
    expect(exportError(denied)).toBe("You do not have permission to export submissions.");
    await expect(api.exportCsv("root", filters, signal)).rejects.toMatchObject({ kind: "failed" });
    await expect(api.exportCsv("root", filters, signal)).rejects.toMatchObject({ code: "exportLimit" });
    await expect(api.exportCsv("root", filters, signal)).rejects.toMatchObject({ code: "exportLimit" });
  });
  it("requires authenticated confirmed JSON erasure and scopes metadata-only history", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValueOnce(new Response(JSON.stringify({ allowed: true })))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ total: 0, items: [] })))
      .mockResolvedValueOnce(new Response("private diagnostic", { status: 403 }));
    const api = new InqivoSubmissionsApi(config, fetcher);
    expect(await api.deleteAccess("root/key", signal)).toEqual({ allowed: true });
    await api.erase("root/key", "form-id", "submission/id", signal);
    await api.deletionHistory("root/key", 2, 20, signal);
    expect(fetcher).toHaveBeenNthCalledWith(2, expect.stringContaining("/submissions/root%2Fkey/submission%2Fid/erase"),
      expect.objectContaining({ method: "POST", cache: "no-store", signal, body: JSON.stringify({ formId: "form-id", confirmed: true }),
        headers: { Accept: "application/json", Authorization: "Bearer fixture-token", "Content-Type": "application/json" } }));
    expect(fetcher).toHaveBeenNthCalledWith(3, expect.stringContaining("/submissions/root%2Fkey/deletion-history?page=2&pageSize=20"),
      expect.objectContaining({ method: "GET", cache: "no-store" }));
    await expect(api.erase("root", "form-id", "submission-id", signal)).rejects.toMatchObject({ kind: "forbidden" });
    await expect(api.erase("root", "", "submission-id", signal)).rejects.toMatchObject({ kind: "invalid" });
    expect(fetcher).toHaveBeenCalledTimes(4);
  });
  it("does not read raw error bodies or issue unauthorized requests", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response("private diagnostic", { status: 403 }));
    const error = await new InqivoSubmissionsApi(config, fetcher).detail("root", "id", signal).catch((value: unknown) => value);
    expect(error).toMatchObject({ kind: "forbidden" });
    expect(inboxError(error)).not.toContain("private diagnostic");
    const noToken = vi.fn<typeof fetch>();
    await expect(new InqivoSubmissionsApi({ token: async () => undefined }, noToken).sites(1, 20, signal)).rejects.toMatchObject({ kind: "unauthorized" });
    expect(noToken).not.toHaveBeenCalled();
  });
});
