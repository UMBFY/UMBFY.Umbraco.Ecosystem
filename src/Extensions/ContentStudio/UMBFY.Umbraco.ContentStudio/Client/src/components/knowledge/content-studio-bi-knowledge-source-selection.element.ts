import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import type { ContentStudioLanguage } from "../../api/content-studio-languages.js";
import {
  isSharedProfileKnowledgeSource,
  isWebsiteSharedKnowledgeSource,
} from "../studio/studio-destination.shared.js";
import { knowledgeStatusLabel, labelDocument, sourceDisplayLabel } from "./knowledge-display.helpers.js";
import { knowledgeSharedStyles } from "./knowledge-shared.styles.js";
import type { KnowledgeFormState } from "./knowledge-types.js";
import { contentStudioSelectStyles } from "../../ui/select.js";

@customElement("umbfy-content-studio-bi-knowledge-source-selection")
export class ContentStudioBiKnowledgeSourceSelectionElement extends UmbLitElement {
  @property({ attribute: false }) sources: KnowledgeSourceView[] = [];
  @property({ type: Boolean }) canManage = false;
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) busy = false;
  @property({ type: Boolean }) jobPolling = false;
  @property({ type: Boolean }) knowledgeFormOpen = false;
  @property({ attribute: false }) knowledgeForm!: KnowledgeFormState;
  @property({ type: Boolean }) documentPickerAvailable = false;
  @property({ attribute: false }) languages: ContentStudioLanguage[] = [];
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};
  /** When true (Studio Knowledge destination), label profile-shared vs website-specific rows. */
  @property({ type: Boolean }) distinguishSharedScope = false;

  #fire(type: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  #label(id: string): string {
    return labelDocument(this.documentLabels, id);
  }

  #sourceLabel(source: KnowledgeSourceView): string {
    return sourceDisplayLabel((key) => this.localize.term(key), this.documentLabels, source);
  }

  #statusLabel(status: string): string {
    return knowledgeStatusLabel((key) => this.localize.term(key), status);
  }

  override render() {
    const ro = this.readonly;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biTabKnowledge")}>
        ${this.canManage && !ro
          ? html`<div class="actions">
              <uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-register", { kind: "Manual" })}
                >${this.localize.term("contentStudio_biRegisterManual")}</uui-button
              >
              <uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-register", { kind: "ContentNode" })}
                >${this.localize.term("contentStudio_biRegisterContent")}</uui-button
              >
            </div>`
          : nothing}

        ${this.knowledgeFormOpen ? this.#renderKnowledgeForm() : nothing}

        ${!this.sources.length
          ? html`<p class="empty" role="status">${this.localize.term("contentStudio_biKnowledgeEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_biFieldKind")}</th>
                  <th>${this.localize.term("contentStudio_biFieldLabel")}</th>
                  <th>${this.localize.term("contentStudio_biLanguage")}</th>
                  <th>${this.localize.term("contentStudio_biStatus")}</th>
                  <th>${this.localize.term("contentStudio_biKnowledgeCoverageItems")}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                ${this.sources.map((s) => this.#renderSourceRow(s, ro))}
              </tbody>
            </table>`}
      </uui-box>
    `;
  }

  #scopeHint(s: KnowledgeSourceView) {
    if (!this.distinguishSharedScope) return nothing;
    if (isSharedProfileKnowledgeSource(s)) {
      return html`<div class="meta" data-testid="cs-knowledge-scope-profile-shared">
        ${this.localize.term("contentStudio_knowledgeScopeProfileShared")}
      </div>`;
    }
    if (isWebsiteSharedKnowledgeSource(s)) {
      return html`<div class="meta" data-testid="cs-knowledge-scope-website-shared">
        ${this.localize.term("contentStudio_knowledgeScopeWebsiteShared")}
      </div>`;
    }
    return html`<div class="meta" data-testid="cs-knowledge-scope-website-specific">
      ${this.localize.term("contentStudio_knowledgeScopeWebsiteSpecific")}
    </div>`;
  }

  #renderSourceRow(s: KnowledgeSourceView, ro: boolean) {
    const inaccessible = s.contentAccessible === false;
    return html`<tr>
      <td>${s.sourceKind}</td>
      <td>
        <strong>${this.#sourceLabel(s)}</strong>
        ${this.#scopeHint(s)}
        ${inaccessible
          ? html`<div class="warn" role="status">${this.localize.term("contentStudio_biContentInaccessible")}</div>`
          : nothing}
        ${!inaccessible && s.contentKey
          ? html`<div class="meta">${this.#label(s.siteRootKey)}</div>`
          : nothing}
      </td>
      <td>${s.culture || "—"}</td>
      <td>${this.#statusLabel(s.status)}</td>
      <td>${s.itemCount ?? 0}</td>
      <td>
        <div class="actions">
          <uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-open-detail", { source: s })}
            >${this.localize.term("contentStudio_biKnowledgeViewEvidence")}</uui-button
          >
          ${this.canManage && !ro
            ? html`
                ${!inaccessible &&
                (s.status === "Stale" ||
                  s.status === "Failed" ||
                  s.status === "Registered" ||
                  s.status === "PartiallyExtracted")
                  ? html`<uui-button
                      look="secondary"
                      .disabled=${this.busy || this.jobPolling}
                      @click=${() => this.#fire("umbfy-bi-knowledge-reextract", { source: s })}
                      >${this.localize.term("contentStudio_biKnowledgeReextract")}</uui-button
                    >`
                  : nothing}
                ${!inaccessible
                  ? html`<uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-edit", { source: s })}
                      >${this.localize.term("contentStudio_biOverride")}</uui-button
                    >`
                  : nothing}
                ${(s.itemCount ?? 0) > 0
                  ? html`<uui-button
                      look="secondary"
                      .disabled=${this.busy}
                      @click=${() => this.#fire("umbfy-bi-knowledge-delete-items", { source: s })}
                      >${this.localize.term("contentStudio_biKnowledgeDeleteItems")}</uui-button
                    >`
                  : nothing}
                <uui-button
                  look="secondary"
                  color="danger"
                  .disabled=${this.busy}
                  @click=${() => this.#fire("umbfy-bi-knowledge-delete-source", { source: s })}
                  >${this.localize.term("contentStudio_biKnowledgeDelete")}</uui-button
                >
              `
            : nothing}
        </div>
      </td>
    </tr>`;
  }

  #renderKnowledgeForm() {
    const form = this.knowledgeForm;
    const ro = this.readonly;
    return html`
      <section class="knowledge-form">
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biFieldKind")}</uui-label>
          <uui-input
            label=${this.localize.term("contentStudio_biFieldKind")}
            .value=${form.sourceKind}
            readonly
          ></uui-input>
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biAssignments")}</uui-label>
          <div class="row">
            ${this.documentPickerAvailable && !ro
              ? html`<uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-pick-form-site")}
                  >${this.localize.term("contentStudio_biPickWebsite")}</uui-button
                >`
              : html`<uui-input
                  class="grow"
                  label=${this.localize.term("contentStudio_biSiteRootKey")}
                  .value=${form.siteRootKey}
                  ?readonly=${ro}
                  @input=${(e: Event) =>
                    this.#fire("umbfy-bi-knowledge-form-change", {
                      patch: { siteRootKey: (e.target as HTMLInputElement).value },
                    })}
                ></uui-input>`}
          </div>
          ${form.siteRootKey
            ? html`<span class="meta"
                >${this.localize.term("contentStudio_biSelectedEntity")}: ${this.#label(form.siteRootKey)}</span
              >`
            : nothing}
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
          ${this.languages.length
            ? html`<select
                ?disabled=${ro}
                @change=${(e: Event) =>
                  this.#fire("umbfy-bi-knowledge-form-change", {
                    patch: { culture: (e.target as HTMLSelectElement).value },
                  })}
              >
                <option value="" .selected=${form.culture === ""}></option>
                ${this.languages.map(
                  (lang) => html`<option value=${lang.isoCode} .selected=${lang.isoCode === form.culture}>
                    ${lang.name} (${lang.isoCode})
                  </option>`,
                )}
              </select>`
            : html`<uui-input
                label=${this.localize.term("contentStudio_biLanguage")}
                .value=${form.culture}
                ?readonly=${ro}
                @input=${(e: Event) =>
                  this.#fire("umbfy-bi-knowledge-form-change", {
                    patch: { culture: (e.target as HTMLInputElement).value },
                  })}
              ></uui-input>`}
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biFieldLabel")}</uui-label>
          <uui-input
            label=${this.localize.term("contentStudio_biFieldLabel")}
            .value=${form.displayLabel}
            ?readonly=${ro}
            @input=${(e: Event) =>
              this.#fire("umbfy-bi-knowledge-form-change", {
                patch: { displayLabel: (e.target as HTMLInputElement).value },
              })}
          ></uui-input>
        </uui-form-layout-item>
        ${form.sourceKind === "ContentNode"
          ? html`<uui-form-layout-item>
              <uui-label slot="label">${this.localize.term("contentStudio_biRegisterContent")}</uui-label>
              <div class="row">
                ${this.documentPickerAvailable && !ro
                  ? html`<uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-pick-form-content")}
                      >${this.localize.term("contentStudio_biPickContent")}</uui-button
                    >`
                  : html`<uui-input
                      class="grow"
                      label=${this.localize.term("contentStudio_biRegisterContent")}
                      .value=${form.contentKey}
                      ?readonly=${ro}
                      @input=${(e: Event) =>
                        this.#fire("umbfy-bi-knowledge-form-change", {
                          patch: { contentKey: (e.target as HTMLInputElement).value },
                        })}
                    ></uui-input>`}
              </div>
              ${form.contentKey
                ? html`<span class="meta"
                    >${this.localize.term("contentStudio_biSelectedEntity")}:
                    ${this.#label(form.contentKey)}</span
                  >`
                : nothing}
            </uui-form-layout-item>`
          : html`<uui-form-layout-item>
              <uui-label slot="label">${this.localize.term("contentStudio_biRegisterManual")}</uui-label>
              <uui-textarea
                label=${this.localize.term("contentStudio_biRegisterManual")}
                .value=${form.manualText}
                ?readonly=${ro}
                @input=${(e: Event) =>
                  this.#fire("umbfy-bi-knowledge-form-change", {
                    patch: { manualText: (e.target as HTMLTextAreaElement).value },
                  })}
              ></uui-textarea>
            </uui-form-layout-item>`}
        ${this.canManage && !ro
          ? html`<div class="actions">
              <uui-button look="primary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-knowledge-save")}
                >${this.localize.term("contentStudio_biSaveKnowledge")}</uui-button
              >
              <uui-button look="secondary" @click=${() => this.#fire("umbfy-bi-knowledge-discard-form")}
                >${this.localize.term("contentStudio_biDiscard")}</uui-button
              >
            </div>`
          : nothing}
      </section>
    `;
  }

  static override styles = [contentStudioSelectStyles, knowledgeSharedStyles];
}

export default ContentStudioBiKnowledgeSourceSelectionElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-source-selection": ContentStudioBiKnowledgeSourceSelectionElement;
  }
}