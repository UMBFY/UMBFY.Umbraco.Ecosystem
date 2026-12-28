import { describe, expect, it } from "vitest";
import {
  defaultExpiry,
  describeLimit,
  describeMode,
  groupFeatures,
  missingForKits,
  withKitRequirements,
  type KitRequirement,
  type LicenceFeature,
} from "./licensing.api.js";

const feature = (key: string, group: string): LicenceFeature => ({ key, name: key, group, description: "", core: false, on: false });

const kits: KitRequirement[] = [
  { key: "umbfy.kit.saas", name: "SaaS & Product kit", requires: ["umbfy.kit.saas", "umbfy.component.pricing-table", "umbfy.module.blog"] },
  { key: "umbfy.kit.agency", name: "Agency & Studio kit", requires: ["umbfy.kit.agency", "umbfy.component.team"] },
];

describe("groupFeatures", () => {
  it("keeps catalogue order within and across groups", () => {
    const groups = groupFeatures([feature("a", "Blocks"), feature("m", "Modules"), feature("b", "Blocks")]);
    expect(groups.map((g) => g.group)).toEqual(["Blocks", "Modules"]);
    expect(groups[0].features.map((f) => f.key)).toEqual(["a", "b"]);
  });
});

describe("kit requirements", () => {
  it("lists what a chosen kit needs that the plan leaves out", () => {
    expect(missingForKits(["umbfy.kit.saas", "umbfy.component.pricing-table"], kits)).toEqual([
      { kit: "SaaS & Product kit", missing: ["umbfy.module.blog"] },
    ]);
    expect(missingForKits(["umbfy.component.team"], kits)).toEqual([]);
  });

  it("adds the features of the chosen kits only", () => {
    expect(withKitRequirements(["umbfy.kit.saas"], kits).sort()).toEqual(
      ["umbfy.component.pricing-table", "umbfy.kit.saas", "umbfy.module.blog"].sort(),
    );
  });
});

describe("describeMode", () => {
  it("explains each mode", () => {
    expect(describeMode({ mode: "Development", host: "localhost", plan: null }).text).toContain("every feature is on");
    expect(describeMode({ mode: "Production", host: "example.com", plan: "Business" })).toEqual({ tone: "positive", text: "Licensed: Business." });
    expect(describeMode({ mode: "Production", host: "example.com", plan: "Business", source: "Subscription" }).text).toBe("Licensed: Business, from your UMBFY subscription.");
    expect(describeMode({ mode: "Production", host: "example.com", plan: "Business", source: "Key" }).text).toBe("Licensed: Business, from a licence key.");
    expect(describeMode({ mode: "Grace", host: "example.com", plan: "Business" }).tone).toBe("warning");
    expect(describeMode({ mode: "Free", host: "example.com", plan: null }).tone).toBe("danger");
    expect(describeMode({ mode: "Free", host: "example.com", plan: null }).text).toContain("connect this site to your UMBFY subscription");
    const blocked = { state: "Suspended", usable: false, allFeatures: false, featureCount: 0, reason: "License is suspended." };
    expect(describeMode({ mode: "Free", host: "example.com", plan: null, subscription: blocked }).text).toContain("subscription cannot be used");
  });
});

describe("defaultExpiry", () => {
  it("is one year from today", () => {
    expect(defaultExpiry(new Date(Date.UTC(2026, 9, 23)))).toBe("2027-10-23");
  });
});

describe("describeLimit", () => {
  it("shows what is used when the portal says", () => {
    expect(describeLimit({ key: "starter-kit.websites", name: "New websites", limit: 1, used: 1, remaining: 0 })).toBe("1 of 1 used");
  });

  it("shows only the total when the portal could not be asked", () => {
    expect(describeLimit({ key: "starter-kit.pages", name: "New pages", limit: 10, used: null })).toBe("up to 10");
  });
});
