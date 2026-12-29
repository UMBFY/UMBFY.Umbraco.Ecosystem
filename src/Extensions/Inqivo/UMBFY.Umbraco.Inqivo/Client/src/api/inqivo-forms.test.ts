import { describe, expect, it, vi } from "vitest";
import { FormsError, InqivoFormsApi, formsErrorMessage } from "./inqivo-forms.js";

const config = { base: "https://example.test/", token: async () => "fixture-token" };
const signal = new AbortController().signal;
describe("Inqivo Forms management client", () => {
  it("uses a paginated root selector and bearer auth with no cached results", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify({ total: 0, items: [] })));
    expect(await new InqivoFormsApi(config, fetcher).sites(1, 100, signal)).toEqual({ total: 0, items: [] });
    expect(fetcher).toHaveBeenCalledWith("https://example.test/umbraco/management/api/v1/umbfy/inqivo/forms/sites?page=1&pageSize=100",
      expect.objectContaining({ method: "GET", cache: "no-store", signal, headers: { Accept: "application/json", Authorization: "Bearer fixture-token" } }));
  });
  it("calls browser fetch without the API object as receiver", async () => {
    const fetcher: typeof fetch = function (this: unknown) {
      expect(this).toBeUndefined();
      return Promise.resolve(new Response(JSON.stringify({ total: 0, items: [] })));
    };
    await new InqivoFormsApi(config, fetcher).sites(1, 100, signal);
  });
  it("sends only create inputs and encodes a root as one segment", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify({ summary: {}, definition: {} }), { status: 201 }));
    await new InqivoFormsApi(config, fetcher).create("root/value", "Contact us", "contact", signal);
    expect(fetcher).toHaveBeenCalledWith(expect.stringContaining("/root%2Fvalue"), expect.objectContaining({
      method: "POST", body: JSON.stringify({ displayName: "Contact us", templateKey: "contact" }),
    }));
  });
  it.each([[401, "unauthorized"], [403, "forbidden"], [400, "invalid"], [409, "conflict"], [404, "notFound"], [500, "failed"]])(
    "maps an HTTP %i without rendering the server error body", async (status, kind) => {
      const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response("private diagnostic", { status: Number(status) }));
      await expect(new InqivoFormsApi(config, fetcher).list("root", 1, 20, signal)).rejects.toMatchObject({ kind });
      expect(formsErrorMessage(new FormsError("failed"))).not.toContain("private diagnostic");
    },
  );
  it("reads a scoped draft and writes only its expected revision and approved DTO", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response(JSON.stringify({ summary: {}, definition: {} })));
    const api = new InqivoFormsApi(config, fetcher);
    const definition = { submitLabel: "Send", successMessage: "Thanks", fields: [] };
    await api.get("root", "form/id", signal);
    await api.save("root", "form/id", 7, "Contact", definition, signal);
    await api.publish("root", "form/id", 8, signal);
    expect(fetcher).toHaveBeenNthCalledWith(1, expect.stringContaining("/root/form%2Fid"), expect.objectContaining({ method: "GET", body: undefined }));
    expect(fetcher).toHaveBeenNthCalledWith(2, expect.stringContaining("/root/form%2Fid"), expect.objectContaining({
      method: "PUT", body: JSON.stringify({ expectedRevision: 7, displayName: "Contact", definition }),
    }));
    expect(fetcher).toHaveBeenNthCalledWith(3, expect.stringContaining("/root/form%2Fid/publish"), expect.objectContaining({
      method: "POST", body: JSON.stringify({ expectedRevision: 8 }),
    }));
  });
  it("archives only a saved revision and reads scoped paginated immutable versions", async () => {
    const fetcher = vi.fn<typeof fetch>().mockImplementation(async () => new Response(JSON.stringify({})));
    const api = new InqivoFormsApi(config, fetcher);
    await api.archive("root/key", "form/id", 9, signal);
    await api.versions("root/key", "form/id", 2, 10, signal);
    await api.version("root/key", "form/id", 1, signal);
    expect(fetcher).toHaveBeenNthCalledWith(1, expect.stringContaining("/root%2Fkey/form%2Fid/archive"), expect.objectContaining({
      method: "POST", body: JSON.stringify({ expectedRevision: 9 }), cache: "no-store", signal,
    }));
    expect(fetcher).toHaveBeenNthCalledWith(2, expect.stringContaining("/root%2Fkey/form%2Fid/versions?page=2&pageSize=10"), expect.objectContaining({ method: "GET", body: undefined, cache: "no-store", signal }));
    expect(fetcher).toHaveBeenNthCalledWith(3, expect.stringContaining("/root%2Fkey/form%2Fid/versions/1"), expect.objectContaining({ method: "GET", body: undefined, cache: "no-store", signal }));
  });
  it("rejects archive conflict and denied history without exposing response details", async () => {
    const fetcher = vi.fn<typeof fetch>()
      .mockResolvedValueOnce(new Response(JSON.stringify({ code: "revisionConflict", message: "private diagnostic" }), { status: 409 }))
      .mockResolvedValueOnce(new Response("private diagnostic", { status: 403 }));
    const api = new InqivoFormsApi(config, fetcher);
    await expect(api.archive("root", "form", 1, signal)).rejects.toMatchObject({ kind: "conflict", code: "revisionConflict" });
    await expect(api.versions("root", "form", 1, 10, signal)).rejects.toMatchObject({ kind: "forbidden" });
  });
  it("accepts only allow-listed validation paths/codes and never raw diagnostic text", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify({ code: "invalid",
      message: "private diagnostic", issues: [
        { path: "fields[0].options[1].label", code: "duplicateOptionLabel" },
        { path: "private diagnostic", code: "required" }, { path: "fields", code: "secret-value" },
      ],
    }), { status: 400 }));
    await expect(new InqivoFormsApi(config, fetcher).save("root", "form", 1, "Contact",
      { submitLabel: "Send", successMessage: "Thanks", fields: [] }, signal)).rejects.toMatchObject({
        kind: "invalid", issues: [{ path: "fields[0].options[1].label", code: "duplicateOptionLabel" }],
    });
  });
  it("does not send requests without a token or after cancellation", async () => {
    const fetcher = vi.fn<typeof fetch>();
    await expect(new InqivoFormsApi({ token: async () => undefined }, fetcher).sites(1, 100, signal)).rejects.toMatchObject({ kind: "unauthorized" });
    const controller = new AbortController();
    controller.abort();
    await expect(new InqivoFormsApi(config, fetcher).sites(1, 100, controller.signal)).rejects.toThrow();
    expect(fetcher).not.toHaveBeenCalled();
  });
});
