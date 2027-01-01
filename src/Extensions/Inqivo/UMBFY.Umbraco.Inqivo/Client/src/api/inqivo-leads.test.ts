import { describe, expect, it, vi } from "vitest";
import { InqivoLeadsApi, leadError } from "./inqivo-leads.js";

const config = { base: "https://example.test/", token: async () => "fixture-token" };
const signal = new AbortController().signal;

describe("Inqivo leads API", () => {
  it("keeps name searches out of URLs and uses encoded scoped selectors", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response(JSON.stringify({ total: 0, items: [] })));
    const api = new InqivoLeadsApi(config, fetcher);
    await api.contacts("root/key", 2, 20, "Synthetic name", signal);
    expect(fetcher).toHaveBeenCalledWith("https://example.test/umbraco/management/api/v1/umbfy/inqivo/leads/root%2Fkey/contacts/search",
      expect.objectContaining({ method: "POST", cache: "no-store", signal, body: JSON.stringify({ page: 2, pageSize: 20, search: "Synthetic name", status: null }),
        headers: { Accept: "application/json", Authorization: "Bearer fixture-token", "Content-Type": "application/json" } }));
    await api.submissions("root/key", "lead/id", 1, 20, signal);
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/root%2Fkey/opportunities/lead%2Fid/submissions?page=1&pageSize=20"),
      expect.objectContaining({ method: "GET", cache: "no-store" }));
  });

  it("sends explicit confirmation and revision for privacy operations", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response(null, { status: 204 }));
    const api = new InqivoLeadsApi(config, fetcher);
    await api.eraseLead("root", "lead", 4, signal);
    expect(fetcher).toHaveBeenCalledWith(expect.stringContaining("/root/opportunities/lead/erase"),
      expect.objectContaining({ method: "POST", body: JSON.stringify({ expectedRevision: 4, confirmed: true }) }));
    await api.associate("root", "lead", "form", "submission", false, signal);
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/root/opportunities/lead/unlink"),
      expect.objectContaining({ method: "POST", body: JSON.stringify({ formId: "form", submissionId: "submission", confirmed: true }) }));
  });

  it("keeps note and assignee searches in protected scoped bodies and confirms note deletion", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response(JSON.stringify({ items: [], total: 0 })));
    const api = new InqivoLeadsApi(config, fetcher);
    await api.assignees("root/key", "Example editor", signal);
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/root%2Fkey/assignees/search"),
      expect.objectContaining({ method: "POST", cache: "no-store", body: JSON.stringify({ search: "Example editor" }) }));
    await api.leads("root", 1, 20, "", null, signal, "overdue");
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/opportunities/search"),
      expect.objectContaining({ body: JSON.stringify({ page: 1, pageSize: 20, search: "", status: null, workFilter: "overdue" }) }));
    await api.addNote("root", "lead", 3, "Private note", signal);
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/root/opportunities/lead/notes"),
      expect.objectContaining({ body: JSON.stringify({ expectedRevision: 3, body: "Private note" }) }));
    await api.eraseNote("root", "lead", "note", 4, signal);
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/root/opportunities/lead/notes/note/erase"),
      expect.objectContaining({ body: JSON.stringify({ expectedRevision: 4, confirmed: true }) }));
  });

  it("uses a non-cacheable exact privacy lookup body and supports an empty note-erasure response", async () => {
    const fetcher = vi.fn<typeof fetch>()
      .mockResolvedValueOnce(new Response(JSON.stringify({ items: [], truncated: false })))
      .mockResolvedValueOnce(new Response(null, { status: 204 }));
    const api = new InqivoLeadsApi(config, fetcher);
    await api.privacyLookup("root", null, "privacy@example.invalid", signal);
    expect(fetcher).toHaveBeenCalledWith("https://example.test/umbraco/management/api/v1/umbfy/inqivo/leads/root/privacy/lookup",
      expect.objectContaining({ method: "POST", cache: "no-store", body: JSON.stringify({ recordId: null, email: "privacy@example.invalid" }) }));
    expect(await api.eraseNote("root", "lead", "note", 4, signal)).toBeUndefined();
  });

  it("does not read private error bodies", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response("private diagnostic", { status: 403 }));
    const api = new InqivoLeadsApi(config, fetcher);
    const error = await api.contact("root", "contact", signal).catch((value: unknown) => value);
    expect(leadError(error)).toBe("You do not have permission for this operation on this site.");
  });
});
