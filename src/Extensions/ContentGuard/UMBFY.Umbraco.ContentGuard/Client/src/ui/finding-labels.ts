/** Editor-facing finding labels for Content Health (never raw enum codes). */
export const FINDING_LABEL_KEYS: Record<string, string> = {
  MissingTarget: "contentGuard_health_findingMissingTarget",
  TrashedTarget: "contentGuard_health_findingTrashedTarget",
  UnpublishedTarget: "contentGuard_health_findingUnpublishedTarget",
  UnavailableMedia: "contentGuard_health_findingUnavailableMedia",
  UnresolvableDependency: "contentGuard_health_findingUnresolvableDependency",
  TargetCultureMissing: "contentGuard_health_findingTargetCultureMissing",
  TargetCultureUnpublished: "contentGuard_health_findingTargetCultureUnpublished",
  CultureFallbackUnavailable: "contentGuard_health_findingCultureFallbackUnavailable",
};

export function findingLabelKey(code: string): string | null {
  return FINDING_LABEL_KEYS[code] ?? null;
}

export function findingBadgeColor(
  code: string,
): "positive" | "warning" | "danger" | "default" {
  switch (code) {
    case "MissingTarget":
    case "UnavailableMedia":
    case "UnresolvableDependency":
      return "danger";
    case "TrashedTarget":
    case "UnpublishedTarget":
    case "TargetCultureMissing":
    case "TargetCultureUnpublished":
    case "CultureFallbackUnavailable":
      return "warning";
    default:
      return "default";
  }
}
