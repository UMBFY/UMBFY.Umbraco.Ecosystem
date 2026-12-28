import { describe, expect, it, vi } from "vitest";
import {
  ContentStudioRequestError,
  contentStudioGet,
  contentStudioSendJson,
  formatContentStudioValidationError,
  requestErrorKind,
} from "./content-studio-http.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

describe("content-studio-http validation", () => {
  it("attaches body and validationMessage on failed GET", async () => {
    const fetchImpl = vi.fn(async () => new Response('"Display name is required."', { status: 400 }));
    await expect(
      contentStudioGet("/path", auth, undefined, fetchImpl as unknown as typeof fetch),
    ).rejects.toMatchObject({
      status: 400,
      body: '"Display name is required."',
      validationMessage: "Display name is required.",
    } satisfies Partial<ContentStudioRequestError>);
  });

  it("formats ProblemDetails-style payloads for UI", () => {
    const error = new ContentStudioRequestError(
      400,
      "/x",
      JSON.stringify({
        title: "One or more validation errors occurred.",
        errors: { DisplayName: ["Display name is required."] },
      }),
      undefined,
    );
    expect(formatContentStudioValidationError(error)).toContain("Display name is required.");
    expect(formatContentStudioValidationError(error)).toContain("One or more validation errors occurred.");
  });

  it("maps 401/403 via requestErrorKind", async () => {
    const forbidden = vi.fn(async () => new Response("", { status: 403 }));
    await expect(
      contentStudioSendJson("/x", "POST", auth, {}, undefined, forbidden as unknown as typeof fetch),
    ).rejects.toMatchObject({ status: 403 });
    try {
      await contentStudioSendJson("/x", "POST", auth, {}, undefined, forbidden as unknown as typeof fetch);
    } catch (e) {
      expect(requestErrorKind(e)).toBe("forbidden");
    }
  });
});
