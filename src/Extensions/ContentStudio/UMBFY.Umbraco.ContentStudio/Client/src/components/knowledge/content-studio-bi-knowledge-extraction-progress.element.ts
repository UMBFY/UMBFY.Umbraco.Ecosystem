import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { KnowledgeExtractionJobView } from "../../api/content-studio-knowledge-extraction.api.js";
import { knowledgeSharedStyles } from "./knowledge-shared.styles.js";

@customElement("umbfy-content-studio-bi-knowledge-extraction-progress")
export class ContentStudioBiKnowledgeExtractionProgressElement extends UmbLitElement {
  @property({ attribute: false }) job?: KnowledgeExtractionJobView;
  @property({ type: Boolean }) jobPolling = false;

  override render() {
    const job = this.job;
    if (!job) return nothing;
    const p = job.progress;
    return html`
      <section class="panel" role="status">
        <h3>${this.localize.term("contentStudio_biKnowledgeJobProgress")}</h3>
        <p>
          ${this.localize.term("contentStudio_biStatus")}: <strong>${job.state}</strong>
          ${job.cancelRequested
            ? html` · ${this.localize.term("contentStudio_biKnowledgeCancelRequested")}`
            : nothing}
        </p>
        <ul class="coverage-list">
          <li>
            ${this.localize.term("contentStudio_biKnowledgeProgressDiscovered")}: <strong>${p.discovered}</strong>
          </li>
          <li>
            ${this.localize.term("contentStudio_biKnowledgeProgressExtracted")}: <strong>${p.extracted}</strong>
          </li>
          <li>
            ${this.localize.term("contentStudio_biKnowledgeProgressSkipped")}: <strong>${p.skipped}</strong>
          </li>
          <li>
            ${this.localize.term("contentStudio_biKnowledgeProgressFailed")}: <strong>${p.failed}</strong>
          </li>
          <li>
            ${this.localize.term("contentStudio_biKnowledgeProgressSources")}: <strong>${p.sourcesCompleted}</strong> /
            ${p.sourcesFailed}
          </li>
        </ul>
        ${job.failureMessage ? html`<p class="warn">${job.failureMessage}</p>` : nothing}
        ${this.jobPolling
          ? html`<div class="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>`
          : nothing}
      </section>
    `;
  }

  static override styles = [knowledgeSharedStyles];
}

export default ContentStudioBiKnowledgeExtractionProgressElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-extraction-progress": ContentStudioBiKnowledgeExtractionProgressElement;
  }
}