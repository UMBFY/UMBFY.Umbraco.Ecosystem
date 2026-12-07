import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

export type EmStatusTone = "neutral" | "success" | "warning" | "danger" | "info" | "running";

function toneFromStatus(status: string): EmStatusTone {
  const s = (status ?? "").toLowerCase();

  // "Ready" used to fall through to the info tone, which the backoffice theme paints the same
  // pink-red as the active tab. A healthy system therefore announced itself in the colour
  // everything else uses for trouble. Matched exactly, because "not ready" is the opposite.
  if (s.trim() === "ready") {
    return "success";
  }

  if (["succeeded", "verified", "healthy", "connected", "restored", "approved", "eligible"].some((x) => s.includes(x))) {
    return "success";
  }
  if (["running", "pending", "queued", "cancelling", "validating"].some((x) => s.includes(x))) {
    return "running";
  }
  if (
    ["failed", "mismatch", "unhealthy", "rejected", "blocked", "error", "unauthorized"].some((x) => s.includes(x))
  ) {
    return "danger";
  }
  if (
    ["partial", "warning", "stale", "degraded", "incomplete", "recovery", "unknown"].some((x) => s.includes(x))
  ) {
    return "warning";
  }
  if (["info", "draft"].some((x) => s.includes(x))) {
    return "info";
  }
  return "neutral";
}

@customElement("umbfy-em-status-badge")
export class UmbfyEmStatusBadgeElement extends UmbLitElement {
  @property({ type: String })
  status = "";

  @property({ type: String })
  tone: EmStatusTone | "" = "";

  @property({ type: String })
  label = "";

  override render() {
    const tone = this.tone || toneFromStatus(this.status);
    const text = this.label || this.status || "Unknown";
    return html`<span class="badge tone-${tone}" role="status" aria-label=${text}>${text}</span>`;
  }

  static override styles = css`
    :host {
      display: inline-flex;
    }

    .badge {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      padding: 0.15rem 0.55rem;
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      font-size: var(--uui-type-small-size);
      font-weight: 600;
      line-height: 1.3;
      background: var(--uui-color-surface-alt, transparent);
      color: var(--uui-color-text);
    }

    .badge::before {
      content: "";
      width: 0.45rem;
      height: 0.45rem;
      border-radius: 50%;
      background: currentColor;
      flex-shrink: 0;
    }

    .tone-success {
      color: var(--uui-color-positive, #2e7d32);
      border-color: color-mix(in srgb, currentColor 35%, var(--uui-color-border));
    }

    .tone-warning {
      color: var(--uui-color-warning-standalone, #ef6c00);
      border-color: color-mix(in srgb, currentColor 35%, var(--uui-color-border));
    }

    .tone-danger {
      color: var(--uui-color-danger);
      border-color: color-mix(in srgb, currentColor 35%, var(--uui-color-border));
    }

    .tone-info {
      color: var(--uui-color-current, #1565c0);
      border-color: color-mix(in srgb, currentColor 35%, var(--uui-color-border));
    }

    .tone-running {
      color: var(--uui-color-current, #1565c0);
      border-color: color-mix(in srgb, currentColor 35%, var(--uui-color-border));
    }

    .tone-running::before {
      animation: pulse 1.4s ease-in-out infinite;
    }

    @media (prefers-reduced-motion: reduce) {
      .tone-running::before {
        animation: none;
      }
    }

    @keyframes pulse {
      0%,
      100% {
        opacity: 1;
      }
      50% {
        opacity: 0.35;
      }
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-status-badge": UmbfyEmStatusBadgeElement;
  }
}
