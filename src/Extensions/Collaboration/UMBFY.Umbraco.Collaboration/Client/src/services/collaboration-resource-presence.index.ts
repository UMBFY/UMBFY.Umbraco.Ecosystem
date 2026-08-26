import type {
  ResourceActivity,
  ResourceCollaborator,
  UserPresenceStatus,
} from "./collaboration-realtime.client.js";

/** Per-resource unique-user presence for Team Pulse filter / future tree indicators. */
export interface ResourcePresenceUserState {
  userKey: string;
  displayName: string;
  sessionCount: number;
  activity: ResourceActivity;
  hasUnsavedChanges: boolean;
  status: UserPresenceStatus;
}

export interface ResourcePresenceBucket {
  resourceKey: string;
  resourceType: string;
  resourceId: string;
  displayName: string;
  users: Map<string, ResourcePresenceUserState>;
}

export type ResourcePresenceIndex = Map<string, ResourcePresenceBucket>;

export function normalizeResourceKey(resourceKey: string): string {
  return resourceKey.trim().toLowerCase();
}

export function createEmptyResourcePresenceIndex(): ResourcePresenceIndex {
  return new Map();
}

export function upsertResourceUsers(
  index: ResourcePresenceIndex,
  resource: {
    resourceKey: string;
    resourceType: string;
    resourceId: string;
    displayName: string;
  },
  users: ReadonlyArray<{
    userKey: string;
    displayName: string;
    sessionCount?: number;
    activity?: ResourceActivity;
    hasUnsavedChanges?: boolean;
    status?: string;
  }>,
): ResourcePresenceIndex {
  const key = normalizeResourceKey(resource.resourceKey);
  if (!key) {
    return index;
  }

  const next = new Map(index);
  const bucket: ResourcePresenceBucket = {
    resourceKey: resource.resourceKey,
    resourceType: resource.resourceType,
    resourceId: resource.resourceId,
    displayName: resource.displayName || resource.resourceKey,
    users: new Map(),
  };

  for (const user of users) {
    if (!user.userKey) {
      continue;
    }
    const existing = index.get(key)?.users.get(user.userKey);
    const activity = user.activity ?? existing?.activity ?? "Viewing";
    const status: UserPresenceStatus =
      user.status === "Away" || existing?.status === "Away" ? "Away" : "Online";
    bucket.users.set(user.userKey, {
      userKey: user.userKey,
      displayName: user.displayName || existing?.displayName || "Backoffice user",
      sessionCount: Math.max(1, user.sessionCount ?? existing?.sessionCount ?? 1),
      activity,
      hasUnsavedChanges:
        user.hasUnsavedChanges ??
        existing?.hasUnsavedChanges ??
        activity === "UnsavedChanges",
      status,
    });
  }

  if (bucket.users.size === 0) {
    next.delete(key);
  } else {
    next.set(key, bucket);
  }
  return next;
}

export function uniqueCollaboratorCount(bucket: ResourcePresenceBucket | undefined): number {
  return bucket?.users.size ?? 0;
}

export function strongestActivityForBucket(
  bucket: ResourcePresenceBucket | undefined,
): ResourceActivity | undefined {
  if (!bucket || bucket.users.size === 0) {
    return undefined;
  }
  let strongest: ResourceActivity = "Viewing";
  for (const user of bucket.users.values()) {
    if (user.activity === "UnsavedChanges" || user.hasUnsavedChanges) {
      return "UnsavedChanges";
    }
    if (user.activity === "Editing") {
      strongest = "Editing";
    }
  }
  return strongest;
}

export function collaboratorsFromBucket(
  bucket: ResourcePresenceBucket | undefined,
): ResourceCollaborator[] {
  if (!bucket) {
    return [];
  }
  return [...bucket.users.values()]
    .map(
      (u) =>
        ({
          userKey: u.userKey,
          displayName: u.displayName,
          status: u.status,
          activity: u.activity,
          hasUnsavedChanges: u.hasUnsavedChanges,
          sessionCount: u.sessionCount,
        }) satisfies ResourceCollaborator,
    )
    .sort((a, b) => a.displayName.localeCompare(b.displayName));
}

export function accessiblePresenceLabel(
  displayName: string,
  count: number,
  activity?: ResourceActivity,
): string {
  if (count <= 0) {
    return "";
  }
  if (count === 1 && activity === "Editing") {
    return `Someone is editing ${displayName}`;
  }
  if (count === 1 && activity === "UnsavedChanges") {
    return `Someone has unsaved changes on ${displayName}`;
  }
  return `${count} collaborator${count === 1 ? "" : "s"} on ${displayName}`;
}
