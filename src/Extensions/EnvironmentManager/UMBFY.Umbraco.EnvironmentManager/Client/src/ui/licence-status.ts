/**
 * How the Licensing panel describes the licence it is running on.
 *
 * The panel used to show "Not activated" whenever no signed envelope had been pasted, because the
 * service computes `activated` as `payload is not null` — purely the offline path. A site licensed
 * through the portal therefore read as unlicensed while Professional capabilities were granted and
 * working, which is alarming for a paying customer and prompts support tickets about a licence that
 * is fine.
 *
 * Both routes are legitimate, so both read as active and the panel names which one is in use.
 */
export interface LicenceStatusDisplay {
  /** Badge severity understood by umbfy-em-status-badge. */
  status: "Healthy" | "Warning";
  label: string;
}

export function describeLicenceStatus(
  activated: boolean | undefined,
  hubUsable: boolean | undefined,
  edition?: string,
): LicenceStatusDisplay {
  // Localhost and *.test have every feature (EnvironmentManagerDevelopmentHost).
  if (edition === "Development") {
    return { status: "Healthy", label: "Development site — no licence needed" };
  }

  // A pasted envelope is reported first: it is what keeps a site licensed with no connectivity, so
  // when one is present it is the thing the administrator needs to know about.
  if (activated) {
    return { status: "Healthy", label: "Active — signed licence" };
  }

  if (hubUsable) {
    return { status: "Healthy", label: "Active — UMBFY account" };
  }

  return { status: "Warning", label: "Not licensed" };
}
