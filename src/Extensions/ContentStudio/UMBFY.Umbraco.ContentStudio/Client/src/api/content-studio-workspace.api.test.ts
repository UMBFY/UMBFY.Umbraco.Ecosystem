import { describe, expect, it, vi } from "vitest";
import {
  fetchGenerationPlanPreview,
  fetchGenerationReadiness,
  postGenerationPlanPreview,
} from "./content-studio-workspace.api.js";

describe("content-studio-workspace.api", () => {
  it("fetches readiness for content/site/culture", async () => {
    const body = {
      contentKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001",
      siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
      culture: "en",
      ready: false,
      documentSaved: true,
      canBrowse: true,
      canUpdate: true,
      jobsEnabled: true,
      providerInstalled: false,
      connectionAvailable: false,
      credentialConfigured: false,
      consentRecorded: false,
      keyRingHealthy: true,
      hasWriteEligibleMappings: true,
      contentVersionId: "v1",
      schemaFingerprint: "fp",
      mappingRevision: 1,
      issues: [{ code: "provider-missing", message: "No provider", remedy: "settings-ai" }],
      supportedOperations: ["improve", "generate", "seo", "social", "health-remediate"],
    };
    const fetchImpl = vi.fn(async (url: string) => {
      expect(String(url)).toContain("readiness");
      expect(String(url)).toContain("contentKey=");
      return new Response(JSON.stringify(body), { status: 200 });
    });
    const readiness = await fetchGenerationReadiness(
      async () => ({ token: async () => "t" }),
      {
        contentKey: body.contentKey,
        siteRootKey: body.siteRootKey,
        culture: "en",
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(readiness.ready).toBe(false);
    expect(readiness.issues[0]?.remedy).toBe("settings-ai");
  });

  it("gets and posts plan preview", async () => {
    const plan = {
      operation: "improve",
      scopeKind: "Improve",
      contentKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001",
      contentTypeAlias: "home",
      culture: "en",
      contentVersionId: "v1",
      schemaFingerprint: "fp",
      mappingRevision: 1,
      items: [
        {
          role: "pageHeading",
          propertyTypeKey: "cccccccc-cccc-cccc-cccc-cccccccc0001",
          propertyAlias: "pageTitle",
          label: "pageTitle",
          editorKind: "ShortText",
          bindingFingerprint: "bf",
          mandatory: true,
          maxChars: 200,
          currentValuePreview: "Home",
          supported: true,
        },
      ],
      unsupported: [],
    };
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      if (init?.method === "POST") {
        const body = JSON.parse(String(init.body));
        expect(body.operation).toBe("seo");
      }
      return new Response(JSON.stringify(plan), { status: 200 });
    });
    const getPlan = await fetchGenerationPlanPreview(
      async () => ({ token: async () => "t" }),
      {
        contentKey: plan.contentKey,
        siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
        operation: "improve",
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(getPlan.items).toHaveLength(1);
    const posted = await postGenerationPlanPreview(
      async () => ({ token: async () => "t" }),
      {
        contentKey: plan.contentKey,
        siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
        operation: "seo",
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(posted.scopeKind).toBe("Improve");
  });
});
