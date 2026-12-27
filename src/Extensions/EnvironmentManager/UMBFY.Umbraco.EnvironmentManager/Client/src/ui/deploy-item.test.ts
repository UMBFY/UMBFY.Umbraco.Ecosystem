import { describe, expect, it } from "vitest";
import { canDeploy } from "./deploy-item.js";

describe("canDeploy", () => {
  it("is for administrators and those with the permission", () => {
    expect(canDeploy({ isAdmin: true, fallbackPermissions: [] })).toBe(true);
    expect(canDeploy({ isAdmin: false, fallbackPermissions: ["UMBFY.EnvironmentManager.ExecutePromotion"] })).toBe(true);
    expect(canDeploy({ isAdmin: false, fallbackPermissions: ["Umb.Document.Read"] })).toBe(false);
    expect(canDeploy(undefined)).toBe(false);
  });
});
