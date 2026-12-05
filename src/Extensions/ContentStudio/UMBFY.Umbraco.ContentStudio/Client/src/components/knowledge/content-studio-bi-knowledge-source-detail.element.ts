import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { KnowledgeSourceDetailView } from "../../api/content-studio-knowledge-extraction.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import { knowledgeStatusLabel, sourceDisplayLabel } from "./knowledge-display.helpers.js";
import { knowledgeSharedStyles } from "./knowledge-shared.styles.js";

@customElement("umbfy-content-studio-bi-knowledge-source-detail")
export class ContentStudioBiKnowledgeSourceDetailElement extends UmbLitElement {
  @property({ type: Boolean }) detailLoading = false;
  @property({ attribute: false }) detail?: KnowledgeSourceDetailView;
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};

  #sourceLabel(source: KnowledgeSourceDetailView["source"]): string {
    return sourceDisplayLabel((key) => this.localize.term(key), this.documentLabels, source);
  }

  #statusLabel(status: string): string {
    return knowledgeStatusLabel((key) => this.localize.term(key), status);
  }

  override render() {
    if (this.detailLoading) {
      return html`<uui-box headline=${this.localize.term("contentStudio_biKnowledgeEvidence")}>
        <div class="status" role="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>
      </uui-box>`;
    }
    const detail = this.detail;
    if (!detail) return nothing;
    const source = detail.source;
    const inaccessible = source.contentAccessible === false;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biKnowledgeEvidence")}>
        <p>
          <strong>${this.#sourceLabel(source)}</strong>
          · ${this.#statusLabel(source.status)}
          ${detail.isStale ? html` · ${this.localize.term("contentStudio_biKnowledgeStatusStale")}` : nothing}
        </p>
        ${inaccessible
          ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biContentInaccessible")}</p>`
          : html`<p class="meta">
              ${this.localize.term("contentStudio_biKnowledgeCoverageItems")}: ${detail.itemCount}
              ${source.extractedUtc ? html` · ${source.extractedUtc}` : nothing}
            </p>`}
        ${source.lastError && !inaccessible ? html`<p class="warn">${source.lastError}</p>` : nothing}
        ${!inaccessible && detail.sampleItems.length
          ? html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_biKnowledgeProperty")}</th>
                  <th>${this.localize.term("contentStudio_biKnowledgeExtractedText")}</th>
                </tr>
              </thead>
              <tbody>
                ${detail.sampleItems.map(
                  (item) => html`<tr>
                    <td>${item.propertyAlias}</td>
                    <td>${item.extractedText}</td>
                  </tr>`,
                )}
              </tbody>
            </table>`
          : nothing}
      </uui-box>
    `;
  }

  static override styles = [knowledgeSharedStyles];
}

export default ContentStudioBiKnowledgeSourceDetailElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-source-detail": ContentStudioBiKnowledgeSourceDetailElement;
  }
}