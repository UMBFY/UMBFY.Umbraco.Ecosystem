import { describe, expect, it } from "vitest";
import { buildStudioSetupActions } from "./studio-setup-actions.js";

const aliases = {
  business: "business",
  connectors: "ai-connectors",
  knowledge: "knowledge",
};

describe("buildStudioSetupActions", () => {
  it("recommends profile and AI when genuinely unconfigured", () => {
    const actions = buildStudioSetupActions({
      selectedSiteRootKey: "site-a",
      assignedProfile: undefined,
      aiReady: false,
      profilesFailed: false,
      aiConnectionsFailed: false,
      knowledgeCount: undefined,
      knowledgeFailed: false,
      hrefFor: (alias) => `/${alias}`,
      aliases,
    });
    expect(actions.map((a) => a.id)).toEqual(["profile", "ai"]);
  });

  it("does not recommend profile or AI when those APIs failed", () => {
    const actions = buildStudioSetupActions({
      selectedSiteRootKey: "site-a",
      assignedProfile: undefined,
      aiReady: false,
      profilesFailed: true,
      aiConnectionsFailed: true,
      knowledgeCount: undefined,
      knowledgeFailed: false,
      hrefFor: (alias) => `/${alias}`,
      aliases,
    });
    expect(actions).toEqual([]);
  });

  it("recommends knowledge only for a successful empty source list", () => {
    const empty = buildStudioSetupActions({
      selectedSiteRootKey: "site-a",
      assignedProfile: { id: "p1" },
      aiReady: true,
      profilesFailed: false,
      aiConnectionsFailed: false,
      knowledgeCount: 0,
      knowledgeFailed: false,
      hrefFor: (alias) => `/${alias}`,
      aliases,
    });
    expect(empty.map((a) => a.id)).toEqual(["knowledge"]);

    const failed = buildStudioSetupActions({
      selectedSiteRootKey: "site-a",
      assignedProfile: { id: "p1" },
      aiReady: true,
      profilesFailed: false,
      aiConnectionsFailed: false,
      knowledgeCount: undefined,
      knowledgeFailed: true,
      hrefFor: (alias) => `/${alias}`,
      aliases,
    });
    expect(failed).toEqual([]);
  });
});
