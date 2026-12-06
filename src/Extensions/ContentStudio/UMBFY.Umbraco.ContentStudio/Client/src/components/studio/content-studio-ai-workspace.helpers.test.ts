import { describe, expect, it } from "vitest";
import type { AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import {
  EMPTY_GUID,
  businessBrandStudioHref,
  filterConnectionsForSite,
  formatRecordedUsage,
  isRoadmapOperation,
  isValidProposalId,
  operationIsActionable,
  proposalMatchesStudioCulture,
  resolveContentDisplayName,
} from "./content-studio-ai-workspace.helpers.js";

function conn(partial: Partial<AiConnectionView> & Pick<AiConnectionView, "id">): AiConnectionView {
  return {
    providerId: "openai",
    providerInstalled: true,
    displayName: partial.displayName ?? "Test",
    enabled: partial.enabled ?? true,
    endpointHost: "api.example.com",
    endpointBaseUrl: "https://api.example.com",
    modelId: "gpt-test",
    authenticationMode: "ApiKey",
    settings: {},
    credentialState: "Configured",
    status: partial.status ?? "Available",
    siteScopeKey: partial.siteScopeKey ?? EMPTY_GUID,
    revision: 1,
    createdUtc: "2026-01-01T00:00:00Z",
    createdBy: "user",
    ...partial,
  };
}

describe("formatRecordedUsage", () => {
  it("prefers recorded usage when actual usage is present and not estimated", () => {
    expect(formatRecordedUsage({ actualUsage: 42, estimatedUsage: 99, usageEstimated: false })).toEqual({
      kind: "recorded",
      value: 42,
    });
  });

  it("still reports recorded usage when actual usage is present but flagged estimated", () => {
    expect(formatRecordedUsage({ actualUsage: 10, estimatedUsage: 99, usageEstimated: true })).toEqual({
      kind: "recorded",
      value: 10,
    });
  });

  it("falls back to labeled estimate when only estimated usage is available", () => {
    expect(formatRecordedUsage({ actualUsage: 0, estimatedUsage: 15, usageEstimated: true })).toEqual({
      kind: "estimated",
      value: 15,
    });
  });

  it("omits usage when nothing was recorded", () => {
    expect(formatRecordedUsage({ actualUsage: 0, estimatedUsage: 0, usageEstimated: false })).toEqual({
      kind: "unavailable",
    });
    expect(formatRecordedUsage({})).toEqual({ kind: "unavailable" });
  });
});

describe("filterConnectionsForSite", () => {
  it("keeps installation-wide and site-scoped Available connections", () => {
    const site = "11111111-1111-1111-1111-111111111111";
    const filtered = filterConnectionsForSite(
      [
        conn({ id: "a", siteScopeKey: EMPTY_GUID }),
        conn({ id: "b", siteScopeKey: site }),
        conn({ id: "c", siteScopeKey: "22222222-2222-2222-2222-222222222222" }),
        conn({ id: "d", enabled: false }),
        conn({ id: "e", status: "Unavailable" }),
      ],
      site,
    );
    expect(filtered.map((c) => c.id)).toEqual(["a", "b"]);
  });
});

describe("roadmap operations", () => {
  it("identifies roadmap-only values", () => {
    expect(isRoadmapOperation("block-grid")).toBe(true);
    expect(isRoadmapOperation("improve-existing")).toBe(false);
  });

  it("never treats roadmap ops as actionable", () => {
    expect(operationIsActionable("block-grid", ["improve", "generate"])).toBe(false);
    expect(operationIsActionable("image-generation", undefined)).toBe(false);
  });
});

describe("operationIsActionable", () => {
  it("allows all mapped options when supportedOperations is missing", () => {
    expect(operationIsActionable("improve-existing", undefined)).toBe(true);
  });

  it("maps coarse improve family from supportedOperations", () => {
    expect(operationIsActionable("improve-seo-title", ["improve", "seo"])).toBe(true);
    expect(operationIsActionable("generate-new-text", ["improve"])).toBe(false);
    expect(operationIsActionable("generate-new-text", ["generate"])).toBe(true);
  });
});

describe("proposalMatchesStudioCulture", () => {
  it("matches culture case-insensitively and allows invariant proposals", () => {
    expect(proposalMatchesStudioCulture("en-US", "en-us")).toBe(true);
    expect(proposalMatchesStudioCulture("", "en-US")).toBe(true);
    expect(proposalMatchesStudioCulture("de-DE", "en-US")).toBe(false);
  });
});

describe("isValidProposalId", () => {
  it("rejects empty GUIDs", () => {
    expect(isValidProposalId(EMPTY_GUID)).toBe(false);
    expect(isValidProposalId("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")).toBe(true);
  });
});

describe("resolveContentDisplayName", () => {
  it("falls back to the content key", () => {
    expect(resolveContentDisplayName("key-1", { "key-1": "Home" })).toBe("Home");
    expect(resolveContentDisplayName("missing", {})).toBe("missing");
  });
});

describe("businessBrandStudioHref", () => {
  it("points at the Studio business-brand destination", () => {
    expect(businessBrandStudioHref()).toBe("/section/content-studio/view/business-brand");
  });
});