/** Human-readable status copy — never show raw enums alone. */

export function humanizeConnectionStatus(status: string): string {
  switch ((status ?? "").toLowerCase()) {
    case "healthy":
      return "Healthy";
    case "degraded":
      return "Degraded";
    case "unhealthy":
      return "Unhealthy";
    case "unauthorized":
      return "Unauthorized";
    case "unreachable":
      return "Unreachable";
    case "unknown":
      return "Status unknown";
    case "disabled":
      return "Disabled";
    default:
      return status || "Status unknown";
  }
}

export function humanizeClusterReadiness(value: string): string {
  switch ((value ?? "").toLowerCase()) {
    case "ready":
      return "Ready for promotion";
    case "blockedunhealthynodes":
      return "Blocked — unhealthy nodes";
    case "blockedversionmismatch":
      return "Blocked — version mismatch";
    case "blockedpartialtopology":
      return "Blocked — incomplete topology";
    case "blockedunknownhealth":
      return "Blocked — unknown node health";
    default:
      return value?.replace(/([a-z])([A-Z])/g, "$1 $2") || "Status unknown";
  }
}

export function humanizeActivityKind(kind: string): string {
  switch ((kind ?? "").toLowerCase()) {
    case "deployment":
      return "Promotion";
    case "deploymentevent":
      return "Transfer event";
    case "approval":
      return "Approval";
    case "verification":
      return "Verification";
    case "recovery":
      return "Recovery";
    case "snapshot":
      return "Snapshot";
    case "comparison":
      return "Comparison";
    default:
      return kind || "Activity";
  }
}

export function formatRelativeTime(iso: string, nowMs = Date.now()): string {
  const then = Date.parse(iso);
  if (Number.isNaN(then)) return iso;
  const deltaSec = Math.round((nowMs - then) / 1000);
  if (deltaSec < 60) return `${Math.max(deltaSec, 0)}s ago`;
  const mins = Math.round(deltaSec / 60);
  if (mins < 60) return `${mins}m ago`;
  const hours = Math.round(mins / 60);
  if (hours < 48) return `${hours}h ago`;
  const days = Math.round(hours / 24);
  return `${days}d ago`;
}

export function formatLocalTimestamp(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleString(undefined, {
    day: "numeric",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  });
}
