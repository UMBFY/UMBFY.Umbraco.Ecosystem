import { describe, expect, it } from "vitest";
import {
  UMBFY_EM_ICON_SRC,
  UMBFY_EM_LEGACY_REDIRECTS,
  UMBFY_EM_PACKAGE_VERSION,
  UMBFY_EM_PRIMARY_NAV_ALIASES,
  UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS,
} from "./constants.js";

describe("constants", () => {
  it("uses UMBFY Environment Manager section alias", () => {
    expect(UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS).toBe("UMBFY.EnvironmentManager.Section");
  });

  it("exposes package branding constants", () => {
    expect(UMBFY_EM_PACKAGE_VERSION).toMatch(/^1\./);
    expect(UMBFY_EM_ICON_SRC).toContain("UMBFY.EnvironmentManager");
  });

  it("defines exactly four primary nav aliases", () => {
    expect(UMBFY_EM_PRIMARY_NAV_ALIASES).toHaveLength(4);
    expect(UMBFY_EM_LEGACY_REDIRECTS.compare).toBe("sync-deploy");
    expect(UMBFY_EM_LEGACY_REDIRECTS.deployments).toBe("activity");
  });
});
