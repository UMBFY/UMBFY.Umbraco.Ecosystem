import type { TeamPulseAttention, TeamPulseViewModel } from "./collaboration-team-pulse.model.js";

export type CollaborationHeaderTab = "messages" | "changes" | "team";
export type HeaderAttention = TeamPulseAttention | "editing";

/** A collaborator editing is not the same as a saved remote revision or actual conflict. */
export function headerAttention(model: Pick<TeamPulseViewModel, "attention" | "conflict">): HeaderAttention {
  if (model.conflict?.state === "ConflictRisk") return "conflict";
  if (model.conflict?.state === "RemoteChangeAvailable") return "remote";
  return model.attention === "remote" ? "editing" : model.attention;
}

/** Opening the header brings actionable notifications forward, but keeps a user's tab otherwise. */
export function preferredHeaderTab(
  current: CollaborationHeaderTab,
  attention: HeaderAttention,
  unread?: number,
): CollaborationHeaderTab {
  if (attention === "conflict" || attention === "remote") return "changes";
  if (unread && unread > 0) return "messages";
  if (attention === "editing") return "team";
  return current;
}

export function headerLabel(unread: number | undefined, attention: HeaderAttention): string {
  const base = unread && unread > 0 ? `Collaboration (${unread} unread)` : "Collaboration";
  if (attention === "conflict") return base + " — conflict risk";
  if (attention === "remote") return base + " — new version available";
  if (attention === "editing") return base + " — other editors active";
  return base;
}

export function unreadBadge(unread?: number): string | undefined {
  if (!unread || unread <= 0) return undefined;
  return unread > 99 ? "99+" : String(unread);
}
