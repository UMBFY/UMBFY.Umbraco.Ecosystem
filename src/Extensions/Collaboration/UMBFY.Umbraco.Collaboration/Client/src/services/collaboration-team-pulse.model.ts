import type {
  CollaborationConflictInfo,
  CollaborationTransportClientState,
  PresenceLocationMap,
  PresenceUser,
  ResourceActivity,
  ResourceCollaborator,
  UserPresenceStatus,
} from "./collaboration-realtime.client.js";

export const COLLABORATION_HEADER_ICON = "icon-users";

export type TeamPulseAttention =
  | "none"
  | "remote"
  | "conflict"
  | "reconnecting"
  | "unavailable";

export interface TeamPulseLocationLine {
  label: string;
  activity?: ResourceActivity;
}

export interface TeamPulseUserRow {
  userKey: string;
  displayName: string;
  status: UserPresenceStatus;
  primaryLine: string;
  secondaryCount: number;
  activity?: ResourceActivity;
  hasUnsavedChanges: boolean;
}

export interface TeamPulseViewModel {
  onlineCount: number;
  onlineCountLabel: string;
  attention: TeamPulseAttention;
  accessibleLabel: string;
  transportState: CollaborationTransportClientState;
  presenceReady: boolean;
  /** Compact header status: count, Connecting…, or Unavailable. */
  presenceStatusLabel: string;
  /** True while waiting on the first presence snapshot. */
  isInitializing: boolean;
  /** When set, Team Pulse is filtered to one resource (future tree indicator click). */
  isResourceFiltered: boolean;
  currentResourceKey?: string;
  currentResourceLabel?: string;
  currentResourceRows: TeamPulseUserRow[];
  teamRows: TeamPulseUserRow[];
  conflict?: CollaborationConflictInfo;
  conflictMessage?: string;
  emptyTeamMessage?: string;
  emptyResourceMessage?: string;
  connectionMessage?: string;
}

/** Formats unique online user count for the header badge. */
export function formatOnlineCount(count: number): string {
  if (count < 0) {
    return "0";
  }
  if (count > 99) {
    return "99+";
  }
  return String(count);
}

export function formatActivityLabel(activity: ResourceActivity): string {
  switch (activity) {
    case "UnsavedChanges":
      return "Unsaved changes";
    case "Editing":
      return "Editing";
    default:
      return "Viewing";
  }
}

export function formatStatusLabel(status: UserPresenceStatus): string {
  return status === "Away" ? "Away" : "Online";
}

export function initialsFor(displayName: string): string {
  const parts = displayName
    .trim()
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2);
  if (parts.length === 0) {
    return "?";
  }
  return parts.map((p) => p[0]!.toUpperCase()).join("");
}

export function parseLocationLabel(raw: string | undefined): TeamPulseLocationLine {
  if (!raw) {
    return { label: "" };
  }
  const separator = " · ";
  const idx = raw.lastIndexOf(separator);
  if (idx <= 0) {
    return { label: raw };
  }
  const label = raw.slice(0, idx);
  const activityRaw = raw.slice(idx + separator.length);
  const activity =
    activityRaw === "Unsaved changes"
      ? "UnsavedChanges"
      : activityRaw === "Editing"
        ? "Editing"
        : activityRaw === "Viewing"
          ? "Viewing"
          : undefined;
  return { label, activity };
}

export function buildTeamRows(
  users: readonly PresenceUser[],
  locations: PresenceLocationMap,
  selfUserKey?: string,
): TeamPulseUserRow[] {
  return users
    .map((user) => {
      const location = locations.get(user.userKey);
      const parsed = parseLocationLabel(location);
      // PresenceLocationMap currently stores a single aggregated label.
      // Extra tabs are summarized without exposing session/connection ids.
      const secondaryCount = Math.max(0, (user.activeSessionCount ?? 1) - 1);
      const primaryLine = location
        ? parsed.activity
          ? `${formatActivityLabel(parsed.activity)} · ${parsed.label}`
          : parsed.label
        : formatStatusLabel(user.status);
      const isSelf = Boolean(selfUserKey && user.userKey === selfUserKey);

      return {
        userKey: user.userKey,
        displayName: isSelf ? "You" : user.displayName,
        status: user.status,
        primaryLine,
        secondaryCount,
        activity: parsed.activity,
        hasUnsavedChanges: parsed.activity === "UnsavedChanges",
      } satisfies TeamPulseUserRow;
    })
    .sort((a, b) => {
      // Keep the current session first as "You", then alphabetical.
      if (a.displayName === "You") {
        return -1;
      }
      if (b.displayName === "You") {
        return 1;
      }
      return a.displayName.localeCompare(b.displayName);
    });
}

export function buildCurrentResourceRows(
  collaborators: readonly ResourceCollaborator[],
  selfUserKey?: string,
): TeamPulseUserRow[] {
  return collaborators
    .filter((c) => c.userKey !== selfUserKey)
    .map((c) => ({
      userKey: c.userKey,
      displayName: c.displayName,
      status: (c.status === "Away" ? "Away" : "Online") as UserPresenceStatus,
      primaryLine: formatActivityLabel(c.activity),
      secondaryCount: Math.max(0, (c.sessionCount ?? 1) - 1),
      activity: c.activity,
      hasUnsavedChanges: c.hasUnsavedChanges || c.activity === "UnsavedChanges",
    }))
    .sort((a, b) => {
      const rank = (x: TeamPulseUserRow) =>
        x.hasUnsavedChanges ? 3 : x.activity === "Editing" ? 2 : 1;
      const delta = rank(b) - rank(a);
      return delta !== 0 ? delta : a.displayName.localeCompare(b.displayName);
    });
}

export function resolveAttention(options: {
  transportState: CollaborationTransportClientState;
  conflict?: CollaborationConflictInfo;
  currentResourceWarning?: boolean;
}): TeamPulseAttention {
  if (
    options.transportState === "Disconnected" ||
    options.transportState === "Connecting"
  ) {
    return options.transportState === "Disconnected" ? "unavailable" : "reconnecting";
  }
  if (options.transportState === "Reconnecting") {
    return "reconnecting";
  }
  if (options.conflict?.state === "ConflictRisk") {
    return "conflict";
  }
  if (
    options.conflict?.state === "RemoteChangeAvailable" ||
    options.currentResourceWarning
  ) {
    return "remote";
  }
  return "none";
}

export function buildTeamPulseViewModel(input: {
  users: readonly PresenceUser[];
  locations: PresenceLocationMap;
  collaborators: readonly ResourceCollaborator[];
  transportState: CollaborationTransportClientState;
  presenceReady: boolean;
  currentResourceKey?: string;
  currentResourceLabel?: string;
  conflict?: CollaborationConflictInfo;
  conflictMessage?: string;
  currentResourceWarning?: string;
  selfUserKey?: string;
  /** Filter Team Pulse to this resource key (`content:<guid>` / `media:<guid>`). */
  focusResourceKey?: string;
  focusResourceLabel?: string;
  focusCollaborators?: readonly ResourceCollaborator[];
}): TeamPulseViewModel {
  const onlineUsers = input.users.filter(
    (u) => u.status === "Online" || u.status === "Away",
  );
  const onlineCount = onlineUsers.length;
  const onlineCountLabel = formatOnlineCount(onlineCount);
  const attention = resolveAttention({
    transportState: input.transportState,
    conflict: input.conflict,
    currentResourceWarning: Boolean(input.currentResourceWarning),
  });

  const isResourceFiltered = Boolean(input.focusResourceKey);
  const resourceKey = isResourceFiltered
    ? input.focusResourceKey
    : input.currentResourceKey;
  const resourceLabel = isResourceFiltered
    ? input.focusResourceLabel || input.focusResourceKey
    : input.currentResourceLabel;
  const resourceCollaborators = isResourceFiltered
    ? (input.focusCollaborators ?? [])
    : input.collaborators;

  const currentResourceRows = resourceKey
    ? buildCurrentResourceRows(resourceCollaborators, input.selfUserKey)
    : [];

  const teamRows = isResourceFiltered
    ? []
    : buildTeamRows(onlineUsers, input.locations, input.selfUserKey);

  let emptyTeamMessage: string | undefined;
  let emptyResourceMessage: string | undefined;
  let connectionMessage: string | undefined;
  let presenceStatusLabel: string | undefined;

  // Never treat an in-progress connect as Unavailable — that false status made solo
  // editors think Collaboration had blocked authoring. Only Disconnected is Unavailable.
  const initializing =
    input.transportState === "Connecting" ||
    (input.transportState === "Connected" && !input.presenceReady) ||
    (input.transportState === "Reconnecting" && !input.presenceReady);

  if (initializing) {
    presenceStatusLabel = "Connecting…";
    connectionMessage =
      input.transportState === "Reconnecting"
        ? "Reconnecting to Collaboration…"
        : undefined;
  } else if (input.transportState === "Disconnected") {
    presenceStatusLabel = "Unavailable";
    emptyTeamMessage =
      "Collaboration is temporarily unavailable. You can keep editing and publishing.";
    connectionMessage =
      "Collaboration is temporarily unavailable. You can keep editing and publishing.";
  } else if (input.transportState === "Reconnecting") {
    presenceStatusLabel = formatOnlineCount(onlineCount) + " online";
    connectionMessage = "Reconnecting to Collaboration…";
  } else if (isResourceFiltered) {
    presenceStatusLabel = resourceLabel || "Resource";
  } else {
    presenceStatusLabel = formatOnlineCount(onlineCount) + " online";
    if (onlineCount === 0) {
      emptyTeamMessage = "You're the only editor here right now.";
    }
  }

  if (!resourceKey) {
    emptyResourceMessage = "Open Content or Media to see who's working there.";
  } else if (currentResourceRows.length === 0) {
    emptyResourceMessage = isResourceFiltered
      ? "No collaborators on this item right now."
      : "No one else is on this page right now.";
  }

  const accessibleLabel =
    attention === "unavailable"
      ? "Collaboration — temporarily unavailable"
      : attention === "reconnecting"
        ? "Collaboration — reconnecting"
        : attention === "conflict"
          ? `Collaboration — ${onlineCountLabel} online, conflict risk`
          : isResourceFiltered
            ? `Collaboration — ${resourceLabel || "resource"}`
            : `Collaboration — ${onlineCountLabel} users online`;

  return {
    onlineCount,
    onlineCountLabel,
    attention,
    accessibleLabel,
    transportState: input.transportState,
    presenceReady: input.presenceReady,
    presenceStatusLabel: presenceStatusLabel ?? formatOnlineCount(onlineCount) + " online",
    isInitializing: initializing,
    isResourceFiltered,
    currentResourceKey: resourceKey,
    currentResourceLabel: resourceLabel,
    currentResourceRows,
    teamRows,
    conflict: input.conflict,
    conflictMessage: input.conflictMessage,
    emptyTeamMessage,
    emptyResourceMessage,
    connectionMessage,
  };
}
