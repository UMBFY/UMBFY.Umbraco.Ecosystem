import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type {
  KnowledgeDiscoverResponse,
  KnowledgeEligibleContentView,
  KnowledgeExtractionPreflightResult,
} from "../../api/content-studio-knowledge-extraction.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import { labelDocument } from "./knowledge-display.helpers.js";
import { knowledgeSharedStyles } from "./knowledge-shared.styles.js";

@customElement("umbfy-content-studio-bi-knowledge-discovery-preview")
export class ContentStudioBiKnowledgeDiscoveryPreviewElement extends UmbLitElement {
  @property({ attribute: false }) discover?: KnowledgeDiscoverResponse;
  @property({ attribute: false }) preflight?: KnowledgeExtractionPreflightResult;
  @property({ attribute: false }) selectedCandidateKeys: string[] = [];
  @property({ type: Boolean }) canManage = false;
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) busy = false;
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};

  #term(key: string, ...args: string[]): string {
    return args.length ? this.localize.term(key, ...args) : this.localize.term(key);
  }

  #label(id: string): string {
    return labelDocument(this.documentLabels, id);
  }

  #toggleCandidate(contentKey: string): void {
    this.dispatchEvent(
      new CustomEvent<{ contentKey: string }>("umbfy-bi-knowledge-toggle-candidate", {
        detail: { contentKey },
        bubbles: true,
        composed: true,
      }),
    );
  }

  override render() {
    return html`${this.#renderDiscover()}${this.#renderPreflight()}`;
  }

  #renderDiscover() {
    const discover = this.discover;
    if (!discover) return nothing;
    return html`
      <section class="panel">
        <h3>${this.#term("contentStudio_biKnowledgeDiscoverPreview")}</h3>
        ${discover.truncated
          ? html`<p class="warn" role="status">
              ${this.#term("contentStudio_biKnowledgeDiscoverTruncated", String(discover.truncatedAt))}
            </p>`
          : nothing}
        ${!discover.candidates.length
          ? html`<p class="meta">${this.#term("contentStudio_biKnowledgeDiscoverEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th></th>
                  <th>${this.#term("contentStudio_biPickContent")}</th>
                  <th>${this.#term("contentStudio_biFieldKind")}</th>
                  <th>${this.#term("contentStudio_biStatus")}</th>
                </tr>
              </thead>
              <tbody>
                ${discover.candidates.map((c) => this.#renderCandidateRow(c))}
              </tbody>
            </table>`}
      </section>
    `;
  }

  #renderCandidateRow(c: KnowledgeEligibleContentView) {
    const selected = this.selectedCandidateKeys.includes(c.contentKey);
    return html`<tr>
      <td>
        <input
          type="checkbox"
          .checked=${selected}
          ?disabled=${!this.canManage || this.readonly || this.busy}
          @change=${() => this.#toggleCandidate(c.contentKey)}
          aria-label=${c.name || this.#label(c.contentKey)}
        />
      </td>
      <td>
        <strong>${c.name || this.#label(c.contentKey)}</strong>
        <div class="meta">${c.contentTypeAlias}</div>
      </td>
      <td>${c.contentTypeAlias}</td>
      <td>
        ${c.alreadyRegistered
          ? this.#term("contentStudio_biKnowledgeAlreadyRegistered")
          : this.#term("contentStudio_biKnowledgeEligible")}
      </td>
    </tr>`;
  }

  #renderPreflight() {
    const p = this.preflight;
    if (!p) return nothing;
    return html`
      <section class="panel">
        <h3>${this.#term("contentStudio_biKnowledgePreflight")}</h3>
        <ul class="coverage-list">
          <li>${this.#term("contentStudio_biKnowledgeEligibleSources")}: <strong>${p.eligibleSources}</strong></li>
          <li>${this.#term("contentStudio_biKnowledgeEligibleNodes")}: <strong>${p.eligibleContentNodes}</strong></li>
          <li>${this.#term("contentStudio_biKnowledgeEstimatedItems")}: <strong>${p.estimatedMaxItems}</strong></li>
          <li>
            ${this.#term("contentStudio_biKnowledgeCanExtract")}:
            <strong>${p.canExtract ? this.#term("contentStudio_biKnowledgeYes") : this.#term("contentStudio_biKnowledgeNo")}</strong>
          </li>
        </ul>
        ${p.blockingReasons.length
          ? html`<ul class="warn-list" role="alert">
              ${p.blockingReasons.map((r) => html`<li>${r}</li>`)}
            </ul>`
          : nothing}
        ${p.warnings.length
          ? html`<ul class="meta-list">
              ${p.warnings.map((r) => html`<li>${r}</li>`)}
            </ul>`
          : nothing}
      </section>
    `;
  }

  static override styles = [knowledgeSharedStyles];
}

export default ContentStudioBiKnowledgeDiscoveryPreviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-discovery-preview": ContentStudioBiKnowledgeDiscoveryPreviewElement;
  }
}