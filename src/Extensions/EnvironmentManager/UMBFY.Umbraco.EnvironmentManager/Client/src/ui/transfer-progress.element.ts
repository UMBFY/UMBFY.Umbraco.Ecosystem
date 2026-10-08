import { css, html, nothing, customElement, property, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { DeploymentDto, DeploymentStepDto } from "../api/deployments.api.js";
import "./status-badge.element.js";

function progressPercent(d: DeploymentDto): number | null {
  if (!d.totalSteps || d.totalSteps <= 0) {
    return null;
  }
  const done = Math.min(d.succeededSteps + d.failedSteps, d.totalSteps);
  return Math.round((done / d.totalSteps) * 100);
}

function currentStep(d: DeploymentDto): DeploymentStepDto | undefined {
  const running = d.steps.find((s) => s.status === "Running" || s.status === "Pending");
  if (running) return running;
  return d.steps.find((s) => s.status !== "Succeeded" && s.status !== "Skipped");
}

@customElement("umbfy-em-transfer-progress")
export class UmbfyEmTransferProgressElement extends UmbLitElement {
  @property({ attribute: false })
  deployment?: DeploymentDto;

  @property({ type: String, attribute: "source-name" })
  sourceName = "";

  @property({ type: String, attribute: "target-name" })
  targetName = "";

  override render() {
    const d = this.deployment;
    if (!d) {
      return nothing;
    }
    const pct = progressPercent(d);
    const current = currentStep(d);
    const ordered = [...d.steps].sort((a, b) => a.sequence - b.sequence);

    return html`
      <article class="panel" aria-labelledby="transfer-title">
        <header>
          <div>
            <h2 id="transfer-title">Deployment ${d.id.slice(0, 8)}</h2>
            <p class="route">${this.sourceName || d.sourceEnvironmentId.slice(0, 8)} → ${this.targetName || d.targetEnvironmentId.slice(0, 8)}</p>
          </div>
          <umbfy-em-status-badge status=${d.status}></umbfy-em-status-badge>
        </header>

        <div class="progress-block" aria-live="polite">
          ${pct == null
            ? html`<div class="indet" role="progressbar" aria-valuetext="Indeterminate progress"></div>`
            : html`
                <div
                  class="bar"
                  role="progressbar"
                  aria-valuemin="0"
                  aria-valuemax="100"
                  aria-valuenow=${pct}
                  aria-label="Deployment progress"
                >
                  <span style=${`width:${pct}%`}></span>
                </div>
                <p class="meta">${pct}% · ${d.succeededSteps} / ${d.totalSteps} operations completed${d.failedSteps ? ` · ${d.failedSteps} failed` : ""}</p>
              `}
          <p class="meta">Started ${d.startedUtc}${d.completedUtc ? ` · Completed ${d.completedUtc}` : ""}</p>
          ${current
            ? html`<p class="current"><strong>Current:</strong> ${current.operation} ${current.displayName}</p>`
            : nothing}
          ${d.failureMessage ? html`<p class="error">${d.failureMessage}</p>` : nothing}
        </div>

        ${ordered.length
          ? html`
              <ol class="steps">
                ${repeat(
                  ordered,
                  (s) => s.id,
                  (s) => html`
                    <li class="step status-${s.status.toLowerCase()}">
                      <span class="mark" aria-hidden="true">${s.status === "Succeeded" ? "✓" : s.status === "Failed" ? "✕" : s.status === "Running" ? "●" : "○"}</span>
                      <span>
                        <strong>${s.operation}</strong> ${s.displayName}
                        <span class="meta">${s.status}${s.message ? ` — ${s.message}` : ""}</span>
                      </span>
                    </li>
                  `,
                )}
              </ol>
            `
          : nothing}

        <p class="note">Closing or refreshing the browser does not cancel a running transfer. Progress reflects durable server state.</p>
      </article>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .panel {
      display: grid;
      gap: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-4);
      background: var(--uui-color-surface, transparent);
    }

    header {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-3);
      align-items: flex-start;
      flex-wrap: wrap;
    }

    h2 {
      margin: 0;
      font-size: var(--uui-type-h5-size);
      font-family: var(--uui-font-family-monospace, monospace);
    }

    .route {
      margin: 0.25rem 0 0;
      color: var(--uui-color-text-alt);
    }

    .bar {
      height: 0.5rem;
      border-radius: 999px;
      background: var(--uui-color-border);
      overflow: hidden;
    }

    .bar span {
      display: block;
      height: 100%;
      background: var(--uui-color-current, #1565c0);
      transition: width 0.25s ease;
    }

    .indet {
      height: 0.5rem;
      border-radius: 999px;
      background: linear-gradient(
        90deg,
        var(--uui-color-border) 0%,
        var(--uui-color-current, #1565c0) 50%,
        var(--uui-color-border) 100%
      );
      background-size: 200% 100%;
      animation: slide 1.4s linear infinite;
    }

    @keyframes slide {
      from {
        background-position: 100% 0;
      }
      to {
        background-position: -100% 0;
      }
    }

    @media (prefers-reduced-motion: reduce) {
      .bar span {
        transition: none;
      }
      .indet {
        animation: none;
      }
    }

    .meta {
      margin: 0.35rem 0 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .current {
      margin: 0.5rem 0 0;
    }

    .error {
      margin: 0.5rem 0 0;
      color: var(--uui-color-danger);
    }

    .steps {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-2);
      max-height: 18rem;
      overflow: auto;
    }

    .step {
      display: grid;
      grid-template-columns: 1.25rem 1fr;
      gap: var(--uui-size-space-2);
      align-items: start;
      font-size: var(--uui-type-small-size);
    }

    .step .meta {
      display: block;
      margin: 0;
    }

    .note {
      margin: 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-transfer-progress": UmbfyEmTransferProgressElement;
  }
}
