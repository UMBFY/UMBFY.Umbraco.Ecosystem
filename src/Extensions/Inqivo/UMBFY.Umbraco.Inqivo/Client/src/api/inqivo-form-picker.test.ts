import { describe, expect, it, vi } from "vitest";
import { InqivoFormPickerApi, canonicalFormKey, pickerContext, pickerError } from "./inqivo-form-picker.js";

const documentKey = "a1000000-0000-4000-8000-000000000001";
const parentKey = "a1000000-0000-4000-8000-000000000002";
const formId = "a1000000-0000-4000-8000-000000000003";
const signal = new AbortController().signal;
const config = { base: "https://example.test/", token: async () => "fixture-token" };

describe("Inqivo published form picker", () => {
  it("accepts only canonical GUIDs and native document/parent selectors", () => {
    expect(canonicalFormKey(documentKey.toUpperCase())).toBe(documentKey);
    expect(canonicalFormKey("00000000-0000-0000-0000-000000000000")).toBeUndefined();
    expect(canonicalFormKey({ id: documentKey })).toBeUndefined();
    expect(pickerContext(documentKey, false, parentKey)).toEqual({ documentKey, parentKey: null });
    expect(pickerContext(documentKey, true, parentKey)).toEqual({ documentKey: null, parentKey });
    expect(pickerContext(documentKey, true, null)).toBeUndefined();
    expect(pickerContext(documentKey, undefined, parentKey)).toBeUndefined();
  });

  it("uses bounded POST searches and validates selected IDs without a management or public API", async () => {
    const fetcher = vi.fn<typeof fetch>()
      .mockResolvedValueOnce(new Response(JSON.stringify({ items: [{ id: formId, displayName: "Published contact" }], hasMore: false })))
      .mockResolvedValueOnce(new Response(JSON.stringify({ id: formId, displayName: "Published contact" })));
    const api = new InqivoFormPickerApi(config, fetcher);
    const context = pickerContext(documentKey, false, null)!;
    expect((await api.search(context, "Contact", 1, 20, signal)).items).toHaveLength(1);
    expect(fetcher).toHaveBeenCalledWith("https://example.test/umbraco/management/api/v1/umbfy/inqivo/form-picker/search",
      expect.objectContaining({ method: "POST", cache: "no-store", signal,
        body: JSON.stringify({ documentKey, parentKey: null, search: "Contact", page: 1, pageSize: 20 }),
        headers: { Accept: "application/json", Authorization: "Bearer fixture-token", "Content-Type": "application/json" } }));
    expect((await api.resolve(context, formId, signal)).id).toBe(formId);
    expect(fetcher).toHaveBeenLastCalledWith(expect.stringContaining("/form-picker/resolve"),
      expect.objectContaining({ body: JSON.stringify({ documentKey, parentKey: null, formId }) }));
  });

  it("rejects mismatched results, denied reads and canceled requests without exposing error bodies", async () => {
    const fetcher = vi.fn<typeof fetch>()
      .mockResolvedValueOnce(new Response(JSON.stringify({ id: documentKey, displayName: "Unexpected" })))
      .mockResolvedValueOnce(new Response("Private diagnostics", { status: 403 }));
    const ctx = pickerContext(documentKey, false, null)!;
    const api = new InqivoFormPickerApi(config, fetcher);
    await expect(api.resolve(ctx, formId, signal)).rejects.toThrow();
    const denied = await api.search(ctx, "", 1, 20, signal).catch((error: unknown) => error);
    expect(pickerError(denied)).toBe("You do not have permission to select forms for this page.");
    const aborted = new AbortController(); aborted.abort();
    await expect(api.resolve(ctx, formId, aborted.signal)).rejects.toThrow();
    expect(fetcher).toHaveBeenCalledTimes(2);
  });
});
