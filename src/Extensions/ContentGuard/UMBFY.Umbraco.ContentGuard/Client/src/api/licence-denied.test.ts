import { describe, expect, it } from "vitest";
import {
  attachLicenceDenial,
  isLicenceDenied,
  type ContentGuardRequestError,
} from "./licence-denied.js";

function error(status: number): ContentGuardRequestError {
  const e = new Error(`failed (${status})`) as ContentGuardRequestError;
  e.status = status;
  return e;
}

function response(status: number, body?: unknown): Response {
  return {
    status,
    clone: () => ({
      json: async () => {
        if (body === undefined) {
          throw new SyntaxError("not json");
        }
        return body;
      },
    }),
  } as unknown as Response;
}

describe("attachLicenceDenial", () => {
  it("attaches the capability, edition and upgrade link on a licensing refusal", async () => {
    const attached = await attachLicenceDenial(
      error(403),
      response(403, {
        unauthorized: true,
        capability: "ContentGuard.ContentHealth",
        edition: "Free",
        manageSubscriptionUrl: "https://portal.umbfy.com/plans",
        title: "UMBFY licence required",
        detail: "Your plan does not include Content Health.",
      }),
    );

    expect(isLicenceDenied(attached)).toBe(true);
    expect(attached.licence).toMatchObject({
      capability: "ContentGuard.ContentHealth",
      edition: "Free",
      manageSubscriptionUrl: "https://portal.umbfy.com/plans",
    });
  });

  it("leaves a non-403 error untouched", async () => {
    const attached = await attachLicenceDenial(error(500), response(500, { capability: "x" }));

    expect(attached.licence).toBeUndefined();
    expect(isLicenceDenied(attached)).toBe(false);
  });

  it("treats a 403 that is not a licence payload as a plain 403", async () => {
    const attached = await attachLicenceDenial(error(403), response(403, { message: "forbidden" }));

    expect(attached.licence).toBeUndefined();
    expect(isLicenceDenied(attached)).toBe(false);
  });

  it("does not throw when the body is not JSON", async () => {
    const attached = await attachLicenceDenial(error(403), response(403));

    expect(attached.licence).toBeUndefined();
  });

  it("accepts a payload that carries only the unauthorized flag", async () => {
    const attached = await attachLicenceDenial(error(403), response(403, { unauthorized: true }));

    expect(isLicenceDenied(attached)).toBe(true);
    expect(attached.licence?.manageSubscriptionUrl).toBeNull();
  });
});

describe("isLicenceDenied", () => {
  it("rejects values that are not errors", () => {
    expect(isLicenceDenied(undefined)).toBe(false);
    expect(isLicenceDenied("403")).toBe(false);
    expect(isLicenceDenied({ status: 403, licence: {} })).toBe(false);
  });

  it("rejects a 403 with no licence payload", () => {
    expect(isLicenceDenied(error(403))).toBe(false);
  });
});

describe("paid surfaces render an upgrade path, not a failure", () => {
  it("Content Health and Impact both branch on a licensing refusal", async () => {
    const { readFileSync } = await import("node:fs");
    const { resolve } = await import("node:path");
    const root = resolve(import.meta.dirname, "..");

    for (const file of ["components/content-guard-dashboard.element.ts", "components/impact.element.ts"]) {
      const source = readFileSync(resolve(root, file), "utf8");
      expect(source, file).toContain("isLicenceDenied");
      expect(source, file).toContain("_licenceDenied");
      expect(source, file).toContain("contentGuard_licence_requiredTitle");
    }
  });
});
