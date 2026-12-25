import { describe, expect, it, vi } from "vitest";
import {
  ContentStudioRequestError,
  fetchContentStudioStatus,
  statusErrorKind,
  type ContentStudioAuthConfig,
} from "./content-studio-status.api.js";

const status = { packageId: "UMBFY.Umbraco.ContentStudio", name: "Content Studio", version: "0.3.0" };

function config(token?: string): () => Promise<ContentStudioAuthConfig> {
  return async () => ({ base: "https://site.test", token: async () => token, credentials: "same-origin" });
}

function respond(statusCode: number, body: unknown = status) {
  return vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: statusCode }));
}

describe("fetchContentStudioStatus", () => {
  it("GETs the status endpoint with the back-office bearer token", async () => {
    const fetchImpl = respond(200);

    await expect(fetchContentStudioStatus(config("abc"), undefined, fetchImpl)).resolves.toEqual(status);

    const [url, init] = fetchImpl.mock.calls[0];
    expect(url).toBe("https://site.test/umbraco/management/api/v1/umbfy/content-studio/status");
    expect(init?.method).toBe("GET");
    expect(init?.credentials).toBe("same-origin");
    expect((init?.headers as Record<string, string>).Authorization).toBe("Bearer abc");
  });

  it("sends no Authorization header when there is no token", async () => {
    const fetchImpl = respond(200);

    await fetchContentStudioStatus(config(undefined), undefined, fetchImpl);

    expect((fetchImpl.mock.calls[0][1]?.headers as Record<string, string>).Authorization).toBeUndefined();
  });

  it.each([401, 403, 500])("throws a request error carrying HTTP %i", async (code) => {
    await expect(fetchContentStudioStatus(config("abc"), undefined, respond(code, {}))).rejects.toMatchObject({
      name: "ContentStudioRequestError",
      status: code,
    });
  });
});

describe("statusErrorKind", () => {
  it("distinguishes access refusals from faults", () => {
    expect(statusErrorKind(new ContentStudioRequestError(401, "/status"))).toBe("unauthorized");
    expect(statusErrorKind(new ContentStudioRequestError(403, "/status"))).toBe("forbidden");
    expect(statusErrorKind(new ContentStudioRequestError(500, "/status"))).toBe("failed");
    expect(statusErrorKind(new TypeError("network"))).toBe("failed");
  });
});
