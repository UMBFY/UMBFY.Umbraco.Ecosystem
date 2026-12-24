import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { BusinessSiteAssignmentView, KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import type {
  KnowledgeDiscoverResponse,
  KnowledgeExtractionJobView,
  KnowledgeExtractionPreflightResult,
} from "../../api/content-studio-knowledge-extraction.api.js";
import { summarizeKnowledgeCoverage } from "../../api/content-studio-knowledge-extraction.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import type { ContentStudioLanguage } from "../../api/content-studio-languages.js";
import { knowledgeStatusLabel, labelDocument } from "./knowledge-display.helpers.js";
import { knowledgeSharedStyles } from "./knowledge-shared.styles.js";
import "./content-studio-bi-knowledge-discovery-preview.element.js";
import "./content-studio-bi-knowledge-extraction-progress.element.js";
import { contentStudioSelectStyles } from "../../ui/select.js";

@customElement("umbfy-content-studio-bi-knowledge-extraction-panel")
export class ContentStudioBiKnowledgeExtractionPanelElement extends UmbLitElement {
  @property({ type: Boolean }) canManage = false;
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) busy = false;
  @property({ type: Boolean }) jobActive = false;
  @property({ type: Boolean }) jobPolling = false;
  @property({ type: Boolean }) documentPickerAvailable = false;
  @property({ attribute: false }) assignments: BusinessSiteAssignmentView[] = [];
  @property({ attribute: false }) languages: ContentStudioLanguage[] = [];
  @property() extractSiteRootKey = "";
  @property() extractCulture = "";
  @property({ attribute: false }) extractContentKeys: string[] = [];
  @property({ type: Boolean }) includeDescendants = true;
  @property({ attribute: false }) discover?: KnowledgeDiscoverResponse;
  @property({ attribute: false }) preflight?: KnowledgeExtractionPreflightResult;
  @property({ attribute: false }) job?: KnowledgeExtractionJobView;
  @property({ attribute: false }) selectedCandidateKeys: string[] = [];
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};
  /** Coverage summary inputs — derived from registered sources list in the parent. */
  @property({ attribute: false }) coverageSources: KnowledgeSourceView[] = [];

  #fire(type: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  #label(id: string): string {
    return labelDocument(this.documentLabels, id);
  }

  #statusLabel(status: string): string {
    return knowledgeStatusLabel((key) => this.localize.term(key), status);
  }

  override render() {
    const coverage = summarizeKnowledgeCoverage(this.coverageSources);
    const ro = this.readonly;

    return html`
      <uui-box headline=${this.localize.term("contentStudio_biKnowledgeExtraction")}>
        <p class="meta">${this.localize.term("contentStudio_biKnowledgeExtractionHelp")}</p>

        <section class="coverage" aria-label=${this.localize.term("contentStudio_biKnowledgeCoverage")}>
          <h3>${this.localize.term("contentStudio_biKnowledgeCoverage")}</h3>
          <ul class="coverage-list">
            <li>${this.localize.term("contentStudio_biKnowledgeCoverageTotal")}: <strong>${coverage.total}</strong></li>
            <li>${this.#statusLabel("Extracted")}: <strong>${coverage.extracted}</strong></li>
            <li>${this.#statusLabel("Stale")}: <strong>${coverage.stale}</strong></li>
            <li>${this.#statusLabel("Registered")}: <strong>${coverage.registered}</strong></li>
            <li>${this.#statusLabel("Failed")}: <strong>${coverage.failed}</strong></li>
            <li>
              ${this.localize.term("contentStudio_biKnowledgeCoverageItems")}: <strong>${coverage.itemCount}</strong>
            </li>
          </ul>
        </section>

        ${this.canManage && !ro ? this.#renderScopeForm() : nothing}

        <umbfy-content-studio-bi-knowledge-discovery-preview
          .discover=${this.discover}
          .preflight=${this.preflight}
          .selectedCandidateKeys=${this.selectedCandidateKeys}
          .canManage=${this.canManage}
          .readonly=${this.readonly}
          .busy=${this.busy}
          .documentLabels=${this.documentLabels}
          @umbfy-bi-knowledge-toggle-candidate=${(e: Event) => {
            e.stopPropagation();
            this.#fire("umbfy-bi-knowledge-toggle-candidate", (e as CustomEvent).detail);
          }}
        ></umbfy-content-studio-bi-knowledge-discovery-preview>

        <umbfy-content-studio-bi-knowledge-extraction-progress
          .job=${this.job}
          .jobPolling=${this.jobPolling}
        ></umbfy-content-studio-bi-knowledge-extraction-progress>
      </uui-box>
    `;
  }

  #renderScopeForm() {
    const disabled = this.busy || this.jobActive;
    return html`
      <div class="grid">
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biAssignments")}</uui-label>
          <div class="row">
            ${this.documentPickerAvailable
              ? html`<uui-button look="secondary" .disabled=${disabled} @click=${() => this.#fire("umbfy-bi-knowledge-pick-extract-site")}
                  >${this.localize.term("contentStudio_biPickWebsite")}</uui-button
                >`
              : nothing}
            ${this.assignments.length
              ? html`<select
                  ?disabled=${disabled}
                  @change=${(e: Event) =>
                    this.#fire("umbfy-bi-knowledge-extract-site-change", {
                      siteRootKey: (e.target as HTMLSelectElement).value,
                    })}
                >
                  <option value="" .selected=${this.extractSiteRootKey === ""}></option>
                  ${this.assignments.map(
                    (a) => html`<option value=${a.siteRootKey} .selected=${a.siteRootKey === this.extractSiteRootKey}>
                      ${this.#label(a.siteRootKey)}
                    </option>`,
                  )}
                </select>`
              : nothing}
          </div>
          ${this.extractSiteRootKey
            ? html`<span class="meta"
                >${this.localize.term("contentStudio_biSelectedEntity")}:
                ${this.#label(this.extractSiteRootKey)}</span
              >`
            : nothing}
        </uui-form-layout-item>

        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
          ${this.languages.length
            ? html`<select
                ?disabled=${disabled}
                @change=${(e: Event) =>
                  this.#fire("umbfy-bi-knowledge-extract-culture-change", {
                    culture: (e.target as HTMLSelectElement).value,
                  })}
              >
                <option value="" .selected=${this.extractCulture === ""}></option>
                ${this.languages.map(
                  (lang) => html`<option value=${lang.isoCode} .selected=${lang.isoCode === this.extractCulture}>
                    ${lang.name} (${lang.isoCode})
                  </option>`,
                )}
              </select>`
            : html`<uui-input
                label=${this.localize.term("contentStudio_biLanguage")}
                .value=${this.extractCulture}
                ?readonly=${disabled}
                @input=${(e: Event) =>
                  this.#fire("umbfy-bi-knowledge-extract-culture-change", {
                    culture: (e.target as HTMLInputElement).value,
                  })}
              ></uui-input>`}
        </uui-form-layout-item>
      </div>

      <uui-form-layout-item>
        <uui-label slot="label">${this.localize.term("contentStudio_biKnowledgeContentScope")}</uui-label>
        <div class="row">
          ${this.documentPickerAvailable
            ? html`<uui-button look="secondary" .disabled=${disabled} @click=${() => this.#fire("umbfy-bi-knowledge-pick-extract-content")}
                >${this.localize.term("contentStudio_biPickContent")}</uui-button
              >`
            : nothing}
          <label class="check">
            <input
              type="checkbox"
              .checked=${this.includeDescendants}
              ?disabled=${disabled}
              @change=${(e: Event) =>
                this.#fire("umbfy-bi-knowledge-include-descendants-change", {
                  includeDescendants: (e.target as HTMLInputElement).checked,
                })}
            />
            ${this.localize.term("contentStudio_biKnowledgeIncludeDescendants")}
          </label>
        </div>
        ${this.extractContentKeys.length
          ? html`<ul class="chips">
              ${this.extractContentKeys.map(
                (key) => html`<li>
                  ${this.#label(key)}
                  <uui-button
                    look="secondary"
                    .disabled=${disabled}
                    @click=${() => this.#fire("umbfy-bi-knowledge-remove-extract-content", { contentKey: key })}
                    >×</uui-button
                  >
                </li>`,
              )}
            </ul>`
          : html`<p class="meta">${this.localize.term("contentStudio_biKnowledgeContentScopeHint")}</p>`}
      </uui-form-layout-item>

      <div class="actions">
        <uui-button look="secondary" .disabled=${disabled} @click=${() => this.#fire("umbfy-bi-knowledge-discover")}
          >${this.localize.term("contentStudio_biKnowledgeDiscover")}</uui-button
        >
        <uui-button look="secondary" .disabled=${disabled} @click=${() => this.#fire("umbfy-bi-knowledge-preflight")}
          >${this.localize.term("contentStudio_biKnowledgePreflight")}</uui-button
        >
        <uui-button look="primary" .disabled=${disabled} @click=${() => this.#fire("umbfy-bi-knowledge-extract")}
          >${this.localize.term("contentStudio_biKnowledgeExtract")}</uui-button
        >
        ${this.jobActive
          ? html`<uui-button look="secondary" color="danger" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-knowledge-cancel-job")}
              >${this.localize.term("contentStudio_biKnowledgeCancel")}</uui-button
            >`
          : nothing}
      </div>
    `;
  }

  static override styles = [contentStudioSelectStyles, knowledgeSharedStyles];
}

export default ContentStudioBiKnowledgeExtractionPanelElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-extraction-panel": ContentStudioBiKnowledgeExtractionPanelElement;
  }
}