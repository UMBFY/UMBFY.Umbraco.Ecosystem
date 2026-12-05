import type { BusinessProfileView } from "../api/content-studio-business-profiles.api.js";

export type StudioWebsiteOption = {
  key: string;
  name: string;
  path?: string;
  profileId?: string;
  profileName?: string;
};

/** Pure helper — authorized roots only; profiles enrich, never invent websites. */
export function mergeAuthorizedWebsitesWithProfiles(
  roots: Array<{ key: string; name: string; path?: string }>,
  profiles: BusinessProfileView[],
): StudioWebsiteOption[] {
  const assignmentBySite = new Map<string, { profileId: string; profileName: string }>();
  for (const profile of profiles) {
    if (profile.status === "Archived") continue;
    for (const assignment of profile.assignments ?? []) {
      const key = assignment.siteRootKey?.trim();
      if (!key || assignmentBySite.has(key)) continue;
      assignmentBySite.set(key, {
        profileId: profile.id,
        profileName: profile.displayName,
      });
    }
  }

  return roots.map((root) => {
    const assignment = assignmentBySite.get(root.key);
    return {
      key: root.key,
      name: root.name,
      path: root.path,
      profileId: assignment?.profileId,
      profileName: assignment?.profileName,
    };
  });
}

/** Prefer stored selection when still authorized; otherwise first authorized option. */
export function pickAuthorizedKey(
  options: Array<{ key: string }>,
  preferred?: string,
): string | undefined {
  if (preferred && options.some((o) => o.key === preferred)) return preferred;
  return options[0]?.key;
}

export function pickAuthorizedCulture(
  cultures: Array<{ isoCode: string; isDefault?: boolean }>,
  preferred?: string,
): string | undefined {
  if (preferred && cultures.some((c) => c.isoCode === preferred)) return preferred;
  return cultures.find((c) => c.isDefault)?.isoCode ?? cultures[0]?.isoCode;
}
