import { css, html, nothing, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type {
  ActivityDetailsModalData,
  ActivityDetailsModalValue,
} from "./activity-details.modal.token.js";
import { formatLocalTimestamp } from "../ui/status-copy.js";
import "../ui/status-badge.element.js";
import "../ui/transfer-progress.element.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";

@customElement("umbfy-em-activity-details-modal")
export class UmbfyEmActivityDetailsModalElement extends UmbModalBaseElement<
  ActivityDetailsModalData,
  ActivityDetailsModalValue
> {
  override render() {
    const d = this.data?.deployment;
    if (!d) return nothing;
    return html`
      <umb-body-layout headline="Deployment details">
        <uui-box>
          <dl class="grid">
            <dt>Status</dt>
            <dd><umbfy-em-status-badge status=${d.status}></umbfy-em-status-badge></dd>
            <dt>Route</dt>
            <dd>${this.data?.sourceName} → ${this.data?.targetName}</dd>
            <dt>Started</dt>
            <dd>${formatLocalTimestamp(d.startedUtc)}</dd>
            <dt>Completed</dt>
            <dd>${d.completedUtc ? formatLocalTimestamp(d.completedUtc) : "—"}</dd>
            <dt>Plan</dt>
            <dd><code>${d.planId}</code></dd>
            <dt>Deployment</dt>
            <dd><code>${d.id}</code></dd>
            <dt>Started by</dt>
            <dd>${d.startedBy || "—"}</dd>
            <dt>Steps</dt>
            <dd>${d.succeededSteps}/${d.totalSteps} succeeded${d.failedSteps ? ` · ${d.failedSteps} failed` : ""}</dd>
            ${d.failureMessage
              ? html`<dt>Failure</dt><dd>${d.failureCode ? `${d.failureCode}: ` : ""}${d.failureMessage}</dd>`
              : nothing}
            <dt>Fingerprint</dt>
            <dd><code>${d.deploymentFingerprint}</code></dd>
          </dl>

          <umbfy-em-transfer-progress
            .deployment=${d}
            source-name=${this.data?.sourceName ?? ""}
            target-name=${this.data?.targetName ?? ""}
          ></umbfy-em-transfer-progress>

          <p class="muted">
            Closing this dialog does not cancel a running transfer. Progress continues server-side. Recovery eligibility
            is assessed by the server and is not a full database rollback.
          </p>
          <p class="muted">Only fields returned by the API are shown — missing values are not invented.</p>
        </uui-box>

        <div slot="actions">
          <uui-button
            look="secondary"
            href=${`${UMBFY_EM_SECTION_PATH}/view/sync-deploy`}
            label="Open Sync & Deploy"
            @click=${() => this._submitModal()}
          ></uui-button>
          <uui-button look="primary" label="Close" @click=${() => this._submitModal()}></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .grid {
      display: grid;
      grid-template-columns: 8rem 1fr;
      gap: var(--uui-size-space-2);
      margin: 0 0 var(--uui-size-space-4);
    }
    dt {
      color: var(--uui-color-text-alt);
    }
    dd {
      margin: 0;
      word-break: break-word;
    }
    .muted {
      color: var(--uui-color-text-alt);
      font-size: 0.9rem;
    }
    code {
      font-size: 0.85em;
    }
  `;
}

export default UmbfyEmActivityDetailsModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-activity-details-modal": UmbfyEmActivityDetailsModalElement;
  }
}
