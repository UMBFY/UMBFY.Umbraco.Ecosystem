import { describe, expect, it } from "vitest";
import { findingBadgeColor, findingLabelKey, FINDING_LABEL_KEYS } from "./finding-labels.js";

describe("finding labels", () => {
  it("maps machine codes to localization keys", () => {
    expect(findingLabelKey("MissingTarget")).toBe(
      "contentGuard_health_findingMissingTarget",
    );
    expect(findingLabelKey("TrashedTarget")).toBe(
      "contentGuard_health_findingTrashedTarget",
    );
    expect(findingLabelKey("UnpublishedTarget")).toBe(
      "contentGuard_health_findingUnpublishedTarget",
    );
    expect(findingLabelKey("UnavailableMedia")).toBe(
      "contentGuard_health_findingUnavailableMedia",
    );
    expect(findingLabelKey("UnresolvableDependency")).toBe(
      "contentGuard_health_findingUnresolvableDependency",
    );
    expect(findingLabelKey("TargetCultureMissing")).toBe(
      "contentGuard_health_findingTargetCultureMissing",
    );
    expect(findingLabelKey("TargetCultureUnpublished")).toBe(
      "contentGuard_health_findingTargetCultureUnpublished",
    );
    expect(findingLabelKey("CultureFallbackUnavailable")).toBe(
      "contentGuard_health_findingCultureFallbackUnavailable",
    );
  });

  it("covers every known finding code", () => {
    expect(Object.keys(FINDING_LABEL_KEYS).sort()).toEqual(
      [
        "CultureFallbackUnavailable",
        "MissingTarget",
        "TargetCultureMissing",
        "TargetCultureUnpublished",
        "TrashedTarget",
        "UnavailableMedia",
        "UnpublishedTarget",
        "UnresolvableDependency",
      ].sort(),
    );
  });

  it("assigns semantic badge colors", () => {
    expect(findingBadgeColor("MissingTarget")).toBe("danger");
    expect(findingBadgeColor("TrashedTarget")).toBe("warning");
    expect(findingBadgeColor("Unknown")).toBe("default");
  });
});
