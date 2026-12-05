import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { GenerationJobView } from "../../api/content-studio-jobs.api.js";
import { isCancellableDiscoveryJobState } from "../../api/content-studio-business-discovery.api.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";

const JOB_STATE_TERMS: Record<string, string> = {
  Queued: "contentStudio_aiStudioJobQueued",
  Running: "contentStudio_aiStudioJobRunning",
  Completed: "contentStudio_aiStudioJobCompleted",
  Failed: "contentStudio_aiStudioJobFailed",
  Cancelled: "contentStudio_aiStudioJobCancelled",
};

@customElement("umbfy-content-studio-bi-discovery-progress")
export class ContentStudioBiDiscoveryProgressElement extends UmbLitElement {
  @property({ attribute: false }) job?: GenerationJobView;
  @property({ type: Boolean }) jobPolling = false;
  @property({ type: Boolean }) busy = false;

  #fire(name: string): void {
    this.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true }));
  }

  #jobStateLabel(state: string): string {
    const term = JOB_STATE_TERMS[state];
    return term ? this.localize.term(term) : state;
  }

  override render() {
    const job = this.job;
    if (!job) return nothing;
    const cancellable = isCancellableDiscoveryJobState(job.state, job.cancelRequested);
    return html`
      <section class="panel" role="status">
        <h3>${this.localize.term("contentStudio_biDiscoveryJobProgress")}</h3>
        <p>
          ${this.localize.term("contentStudio_biStatus")}: <strong>${this.#jobStateLabel(job.state)}</strong>
          ${job.cancelRequested
            ? html` · ${this.localize.term("contentStudio_biKnowledgeCancelRequested")}`
            : nothing}
        </p>
        <ul class="meta-list">
          <li>${this.localize.term("contentStudio_biDiscoveryJobAttempts")}: <strong>${job.attemptCount}</strong></li>
          ${job.usageEstimated
            ? html`<li>
                ${this.localize.term("contentStudio_biDiscoveryEstimatedUsage")}: <strong>${job.estimatedUsage}</strong>
              </li>`
            : nothing}
        </ul>
        ${job.failureMessage ? html`<p class="warn">${job.failureMessage}</p>` : nothing}
        ${this.jobPolling
          ? html`<div class="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>`
          : nothing}
        ${cancellable
          ? html`<div class="actions">
              <uui-button look="secondary" color="danger" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-cancel-job")}
                >${this.localize.term("contentStudio_biDiscoveryCancel")}</uui-button
              >
            </div>`
          : nothing}
      </section>
    `;
  }

  static override styles = [discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-progress": ContentStudioBiDiscoveryProgressElement;
  }
}