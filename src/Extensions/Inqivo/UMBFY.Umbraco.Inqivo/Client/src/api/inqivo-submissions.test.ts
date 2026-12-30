import { describe, expect, it, vi } from "vitest";
import { InqivoSubmissionsApi, inboxError } from "./inqivo-submissions.js";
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
