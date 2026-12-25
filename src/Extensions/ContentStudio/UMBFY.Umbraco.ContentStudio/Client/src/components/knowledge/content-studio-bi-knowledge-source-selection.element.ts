import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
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
import { contentStudioSelectStyles, selectOptions } from "../../ui/select.js";
import "../../ui/content-studio-sidebar.element.js";

@customElement("umbfy-content-studio-bi-knowledge-source-selection")
export class ContentStudioBiKnowledgeSourceSelectionElement extends UmbLitElement {
  @property({ attribute: false }) sources: KnowledgeSourceView[] = [];
  @property({ type: Boolean }) canManage = false;
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) busy = false;
  @property({ type: Boolean }) jobPolling = false;
  @property({ type: Boolean }) knowledgeFormOpen = false;
  /** Why the form could not be saved. The page shows its messages behind the sidebar, where nobody sees them. */
  @property() formProblem = "";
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
    const page = form.sourceKind === "ContentNode";
    const change = (patch: Partial<KnowledgeFormState>) => this.#fire("umbfy-bi-knowledge-form-change", { patch });
    const typed = (e: Event) => (e.target as HTMLInputElement).value;
    return html`
      <umbfy-content-studio-sidebar
        .headline=${this.localize.term(page ? "contentStudio_biRegisterContent" : "contentStudio_biRegisterManual")}
        @sidebar-close=${() => this.#fire("umbfy-bi-knowledge-discard-form")}
      >
        <uui-box>
          <p class="meta">${this.localize.term(page ? "contentStudio_biFormPageIntro" : "contentStudio_biFormTextIntro")}</p>
          ${this.formProblem ? html`<p class="warn" role="alert">${this.formProblem}</p>` : nothing}
          <div class="form">
            ${page
              ? this.#renderPick("contentStudio_biFormPage", "contentStudio_biFormPageHelp", "contentStudio_biPickContent", form.contentKey, "umbfy-bi-knowledge-pick-form-content")
              : html`<label>
                  <strong>${this.localize.term("contentStudio_biFormText")}</strong>
                  <span class="meta">${this.localize.term("contentStudio_biFormTextHelp")}</span>
                  <uui-textarea
                    label=${this.localize.term("contentStudio_biFormText")}
                    placeholder=${this.localize.term("contentStudio_biFormTextExample")}
                    rows="8"
                    auto-height
                    .value=${form.manualText}
                    ?readonly=${this.readonly}
                    @input=${(e: Event) => change({ manualText: typed(e) })}
                  ></uui-textarea>
                </label>`}
            <label>
              <strong>${this.localize.term("contentStudio_biFormLabel")}</strong>
              <span class="meta">${this.localize.term("contentStudio_biFormLabelHelp")}</span>
              <uui-input
                label=${this.localize.term("contentStudio_biFormLabel")}
                placeholder=${this.localize.term("contentStudio_biFormLabelExample")}
                .value=${form.displayLabel}
                ?readonly=${this.readonly}
                @input=${(e: Event) => change({ displayLabel: typed(e) })}
              ></uui-input>
            </label>
            ${/* Website and language are the ones chosen on top of the screen. */ this.distinguishSharedScope
              ? nothing
              : this.#renderPick("contentStudio_biFormWebsite", "contentStudio_biFormWebsiteHelp", "contentStudio_biPickWebsite", form.siteRootKey, "umbfy-bi-knowledge-pick-form-site")}
            ${!this.distinguishSharedScope && this.languages.length > 1
              ? html`<label>
                  <strong>${this.localize.term("contentStudio_biLanguage")}</strong>
                  <span class="meta">${this.localize.term("contentStudio_biFormLanguageHelp")}</span>
                  <select ?disabled=${this.readonly} @change=${(e: Event) => change({ culture: typed(e) })}>
                    ${selectOptions([
                      { name: this.localize.term("contentStudio_biFormAllLanguages"), value: "", selected: !form.culture },
                      ...this.languages.map((l) => ({ name: l.name, value: l.isoCode, selected: l.isoCode === form.culture })),
                    ])}
                  </select>
                </label>`
              : nothing}
          </div>
        </uui-box>
        ${this.canManage && !this.readonly
          ? html`<uui-button
              slot="actions"
              look="primary"
              color="positive"
              label=${this.localize.term("contentStudio_biSaveKnowledge")}
              ?disabled=${this.busy || !(page ? form.contentKey : form.manualText.trim())}
              @click=${() => this.#fire("umbfy-bi-knowledge-save")}
            ></uui-button>`
          : nothing}
      </umbfy-content-studio-sidebar>
    `;
  }

  #renderPick(label: string, help: string, button: string, key: string, event: string) {
    return html`<div>
      <strong>${this.localize.term(label)}</strong>
      <span class="meta">${this.localize.term(help)}</span>
      <div class="row">
        ${key ? html`<span>${this.#label(key)}</span>` : nothing}
        ${this.documentPickerAvailable && !this.readonly
          ? html`<uui-button look="secondary" label=${this.localize.term(button)} @click=${() => this.#fire(event)}></uui-button>`
          : nothing}
      </div>
    </div>`;
  }

  static override styles = [
    contentStudioSelectStyles,
    knowledgeSharedStyles,
    css`
      .form,
      .form > * {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
      }

      .form {
        gap: var(--uui-size-space-5);
        margin-top: var(--uui-size-space-5);
      }

      .form uui-input,
      .form uui-textarea {
        width: 100%;
      }
    `,
  ];
}

export default ContentStudioBiKnowledgeSourceSelectionElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge-source-selection": ContentStudioBiKnowledgeSourceSelectionElement;
  }
}