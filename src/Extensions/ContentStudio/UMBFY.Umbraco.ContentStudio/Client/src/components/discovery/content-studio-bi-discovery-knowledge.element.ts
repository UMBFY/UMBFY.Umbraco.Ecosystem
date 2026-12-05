import { customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import { knowledgeStatusLabel, sourceDisplayLabel } from "../knowledge/knowledge-display.helpers.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";

@customElement("umbfy-content-studio-bi-discovery-knowledge")
export class ContentStudioBiDiscoveryKnowledgeElement extends UmbLitElement {
  @property({ attribute: false }) sources: KnowledgeSourceView[] = [];
  @property({ attribute: false }) selectedSourceIds: Set<string> = new Set();
  @property({ attribute: false }) selectedManualSourceIds: Set<string> = new Set();
  @property({ type: Boolean }) includeCurrentDocuments = true;
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};
  @property({ type: Boolean }) disabled = false;
  @property({ type: Boolean }) loading = false;

  #fire(name: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true, composed: true }));
  }

  override render() {
    if (this.loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_biDiscoverySourcesLoading")}</span>
      </div>`;
    }
    return html`
      <section class="panel">
        <h3>${this.localize.term("contentStudio_biDiscoveryKnowledge")}</h3>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryKnowledgeHint")}</p>
        <label class="check">
          <uui-checkbox
            .checked=${this.includeCurrentDocuments}
            .disabled=${this.disabled}
            @change=${(e: Event) =>
              this.#fire("umbfy-bi-discovery-include-documents-change", {
                checked: (e.target as HTMLInputElement).checked,
              })}
            >${this.localize.term("contentStudio_biDiscoveryIncludeProfile")}</uui-checkbox
          >
        </label>
        ${!this.sources.length
          ? html`<p class="empty" role="status">${this.localize.term("contentStudio_biDiscoveryNoKnowledgeSources")}</p>`
          : html`<ul class="meta-list">
              ${this.sources.map((source) => {
                const manual = source.sourceKind === "Manual";
                const selected = manual
                  ? this.selectedManualSourceIds.has(source.id)
                  : this.selectedSourceIds.has(source.id);
                return html`<li>
                  <label class="check">
                    <uui-checkbox
                      .checked=${selected}
                      .disabled=${this.disabled}
                      @change=${(e: Event) =>
                        this.#fire("umbfy-bi-discovery-source-toggle", {
                          source,
                          checked: (e.target as HTMLInputElement).checked,
                        })}
                    ></uui-checkbox>
                    <span>
                      <strong>${sourceDisplayLabel((t) => this.localize.term(t), this.documentLabels, source)}</strong>
                      <span class="meta">
                        · ${knowledgeStatusLabel((t) => this.localize.term(t), source.status)} ·
                        ${this.localize.term("contentStudio_biKnowledgeCoverageItems")}: ${source.itemCount ?? 0}
                      </span>
                    </span>
                  </label>
                </li>`;
              })}
            </ul>`}
        <p class="meta" role="status">
          ${this.localize.term("contentStudio_biDiscoverySelectedSources")}:
          <strong>${this.selectedSourceIds.size + this.selectedManualSourceIds.size}</strong>
        </p>
      </section>
    `;
  }

  static override styles = [discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-knowledge": ContentStudioBiDiscoveryKnowledgeElement;
  }
}