import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchComponentIntelligenceEntry,
  saveBlockSettings,
  type BlockFieldUse,
  type ComponentIntelligenceEntry,
  type ComponentPropertyIntelligence,
} from "../api/content-studio-component-intelligence.api.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  requestErrorKind,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import { contentStudioSelectStyles, selectOptions } from "../ui/select.js";
import { currentUse, PURPOSE_TERMS, takesNote, useTerm, withChange, type BlockChange } from "./block-settings.helpers.js";
import "./content-studio-ai-mapping.element.js";

/** Matches the limit on the server. */
const MAX_NOTE = 500;

/** What Content Studio does with a block and its fields. Works by itself; a person changes only what is wrong. */
@customElement("umbfy-content-studio-block-settings")
export class ContentStudioBlockSettingsElement extends UmbLitElement {
  @property({ attribute: false })
  typeKey = "";

  @state() private _entry?: ComponentIntelligenceEntry;
  @state() private _loading = true;
  @state() private _message?: string;
  @state() private _failure?: string;
  /** Fields whose note is open for writing. */
  @state() private _notes = new Set<string>();

  #abort = new AbortController();
  #saving: Promise<void> = Promise.resolve();

  override connectedCallback(): void {
    super.connectedCallback();
    if (this.#abort.signal.aborted) {
      this.#abort = new AbortController();
      if (this.hasUpdated) void this.#load();
    }
  }

  override disconnectedCallback(): void {
    this.#abort.abort();
    super.disconnectedCallback();
  }

  override updated(changed: PropertyValues): void {
    if (!changed.has("typeKey")) return;
    this._message = undefined;
    this._failure = undefined;
    this._notes = new Set();
    void this.#load();
  }

  async #auth(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  async #load(): Promise<void> {
    const key = this.typeKey;
    const signal = this.#abort.signal;
    // Taken off the screen first, so that no control keeps showing a choice that was not saved.
    this._entry = undefined;
    this._loading = true;
    if (!key) return;
    try {
      const entry = await fetchComponentIntelligenceEntry(key, () => this.#auth(), signal);
      if (key === this.typeKey) this.#show(entry);
    } catch (error) {
      if (signal.aborted || key !== this.typeKey) return;
      // A type that was never saved is not there yet.
      if (!(error instanceof ContentStudioRequestError && error.status === 404)) this._failure = this.#explain(error);
    } finally {
      if (key === this.typeKey && !signal.aborted) this._loading = false;
    }
  }

  #show(entry: ComponentIntelligenceEntry): void {
    this._entry = entry;
    this.dispatchEvent(new CustomEvent("changed", { detail: entry }));
  }

  #explain(error: unknown): string {
    if (requestErrorKind(error) === "forbidden") return this.localize.term("contentStudio_blockSettingsForbidden");
    return error instanceof ContentStudioRequestError && (error.status === 400 || error.status === 409)
      ? formatContentStudioValidationError(error)
      : this.localize.term("contentStudio_statusFailed");
  }

  /** One after the other, each on the result of the one before, so quick changes do not get in each other's way. */
  #save(change: BlockChange): void {
    const key = this.typeKey;
    this.#saving = this.#saving.then(async () => {
      if (!this._entry || key !== this.typeKey) return;
      this._failure = undefined;
      this._message = undefined;
      try {
        const saved = await saveBlockSettings(key, withChange(this._entry, change), () => this.#auth());
        if (key !== this.typeKey || !saved) return;
        this.#show(saved);
        this._message = this.localize.term("contentStudio_blockSettingsSaved");
      } catch (error) {
        if (key !== this.typeKey) return;
        this._failure = this.#explain(error);
        await this.#load();
      }
    });
  }

  override render() {
    const entry = this._entry;
    return html`
      <div class="says" aria-live="polite">
        ${this._failure
          ? html`<p class="failed" role="alert">
              ${this._failure}
              ${entry || this._loading
                ? nothing
                : html`<uui-button look="secondary" compact label=${this.localize.term("contentStudio_statusRetry")} @click=${() => {
                    this._failure = undefined;
                    void this.#load();
                  }}></uui-button>`}
            </p>`
          : this._message
            ? html`<p class="saved" data-testid="cs-block-saved">${this._message}</p>`
            : nothing}
      </div>
      ${entry
        ? this.#renderSettings(entry)
        : this._loading
          ? html`<uui-loader aria-label=${this.localize.term("contentStudio_statusLoading")}></uui-loader>`
          : this._failure
            ? nothing
            : html`<p class="meta">${this.localize.term("contentStudio_mappingsSaveTypeFirst")}</p>`}
    `;
  }

  #renderSettings(entry: ComponentIntelligenceEntry) {
    return html`<div data-testid="cs-block-settings">
      ${entry.placement.length ? this.#renderBlock(entry) : nothing}
      <h3>${this.localize.term("contentStudio_blocksFields")}</h3>
      ${entry.properties.length === 0
        ? html`<p class="meta">${this.localize.term("contentStudio_blocksNoFields")}</p>`
        : html`<p class="meta">${this.localize.term("contentStudio_blockSettingsFieldsIntro")}</p>
            <ul class="fields">
              ${entry.properties.map((field) => this.#renderField(field))}
            </ul>
            <p class="meta">${this.localize.term("contentStudio_blockSettingsUsesHint")}</p>`}
    </div>`;
  }

  #renderBlock(entry: ComponentIntelligenceEntry) {
    const setBy = entry.purposeSetBy ?? "automatic";
    const automatic = setBy === "automatic";
    return html`
      <umbfy-content-studio-ai-mapping
        block
        .typeKey=${entry.key}
        .openRoles=${entry.settingsRevision ?? 0}
        @mapped=${() => void this.#load()}
      ></umbfy-content-studio-ai-mapping>
      <div class="block">
        <label>
          <span>${this.localize.term("contentStudio_blockSettingsPurpose")}</span>
          <select
            data-testid="cs-block-purpose"
            @change=${(e: Event) => this.#save({ purposeId: (e.target as HTMLSelectElement).value || null })}
          >
            ${selectOptions([
              {
                value: "",
                name: automatic
                  ? this.localize.term("contentStudio_blockSettingsAutomaticIs", this.#purposeName(entry))
                  : this.localize.term("contentStudio_blockSettingsAutomatic"),
                selected: automatic,
              },
              ...PURPOSE_TERMS.map(([id, term]) => ({
                value: id,
                name: this.localize.term(term),
                selected: !automatic && id === entry.purpose.purposeId,
              })),
            ])}
          </select>
          ${setBy === "ai" ? html`<small>${this.localize.term("contentStudio_blockSettingsPurposeByAi")}</small>` : nothing}
        </label>
        <div>
          <uui-toggle
            data-testid="cs-block-ai-may-use"
            label=${this.localize.term("contentStudio_blockSettingsAiMayUse")}
            .checked=${entry.aiMayUse !== false}
            @change=${(e: Event) => this.#save({ aiMayUse: (e.target as HTMLInputElement).checked })}
          ></uui-toggle>
          <small>${this.localize.term("contentStudio_blockSettingsAiMayUseHint")}</small>
        </div>
      </div>
    `;
  }

  #purposeName(entry: ComponentIntelligenceEntry): string {
    const term = PURPOSE_TERMS.find(([id]) => id === entry.purpose.purposeId)?.[1];
    return term ? this.localize.term(term) : entry.purpose.displayName;
  }

  #renderField(field: ComponentPropertyIntelligence) {
    const uses = field.uses ?? [];
    return html`<li data-testid="cs-block-field" data-alias=${field.alias}>
      <div class="name">
        <strong>${field.name}</strong>
        ${field.mandatory ? html`<uui-tag look="secondary">${this.localize.term("contentStudio_blocksRequired")}</uui-tag>` : nothing}
      </div>
      ${uses.length > 1
        ? html`<select
            aria-label=${field.name}
            @change=${(e: Event) => this.#save({ propertyKey: field.key, use: (e.target as HTMLSelectElement).value as BlockFieldUse })}
          >
            ${selectOptions(
              uses.map((use) => ({ value: use, name: this.localize.term(useTerm(use)), selected: use === currentUse(field) })),
            )}
          </select>`
        : html`<span class="fixed">
            ${this.localize.term(field.filledBy === "default" ? "contentStudio_blockUseDefault" : "contentStudio_blockUseYou")}
          </span>`}
      ${takesNote(field) ? this.#renderNote(field) : nothing}
    </li>`;
  }

  #renderNote(field: ComponentPropertyIntelligence) {
    if (!this._notes.has(field.key)) {
      return html`<div class="note">
        ${field.note
          ? html`<span>${this.localize.term("contentStudio_blockSettingsNoteIs", field.note)}</span>`
          : field.helpText
            ? html`<span>${this.localize.term("contentStudio_blockSettingsHelpIs", field.helpText)}</span>`
            : nothing}
        <uui-button
          compact
          look="default"
          data-testid="cs-block-note-open"
          label="${this.localize.term(
            field.note ? "contentStudio_blockSettingsNoteChange" : "contentStudio_blockSettingsNoteAdd",
          )}: ${field.name}"
          @click=${() => (this._notes = new Set([...this._notes, field.key]))}
          >${this.localize.term(
            field.note ? "contentStudio_blockSettingsNoteChange" : "contentStudio_blockSettingsNoteAdd",
          )}</uui-button
        >
      </div>`;
    }
    return html`<label class="note writing">
      <span>${this.localize.term("contentStudio_blockSettingsNote")}</span>
      <textarea
        rows="2"
        maxlength=${MAX_NOTE}
        data-testid="cs-block-note"
        placeholder=${field.helpText || this.localize.term("contentStudio_blockSettingsNoteExample")}
        .value=${field.note ?? ""}
        @change=${(e: Event) => this.#save({ propertyKey: field.key, note: (e.target as HTMLTextAreaElement).value })}
      ></textarea>
    </label>`;
  }

  static override styles = [
    contentStudioSelectStyles,
    css`
      :host {
        display: block;
      }

      h3 {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-2);
        font-size: var(--uui-type-default-size);
      }

      p {
        margin: 0;
      }

      .says {
        min-height: 1.5rem;
      }

      .saved {
        color: var(--uui-color-positive-standalone);
      }

      .failed {
        color: var(--uui-color-danger-standalone);
      }

      .meta,
      .fixed,
      .note,
      small {
        color: var(--uui-color-text-alt);
      }

      small {
        display: block;
        margin-top: var(--uui-size-space-1);
      }

      .block {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
        align-items: start;
        gap: var(--uui-size-space-5);
        margin-top: var(--uui-size-space-4);
      }

      label > span {
        display: block;
        margin-bottom: var(--uui-size-space-1);
        font-weight: 600;
      }

      .fields {
        margin: var(--uui-size-space-3) 0 0;
        padding: 0;
        list-style: none;
      }

      .fields li {
        display: grid;
        grid-template-columns: minmax(0, 1fr) minmax(12rem, 18rem);
        align-items: center;
        gap: var(--uui-size-space-2) var(--uui-size-space-5);
        padding: var(--uui-size-space-4) 0;
        border-bottom: 1px solid var(--uui-color-divider-standalone);
      }

      .fields li:last-child {
        border-bottom: 0;
      }

      .name {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
        overflow-wrap: anywhere;
      }

      .note {
        grid-column: 1 / -1;
        font-size: var(--uui-type-small-size);
        overflow-wrap: anywhere;
      }

      textarea {
        box-sizing: border-box;
        width: 100%;
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: var(--uui-color-text);
        font: inherit;
        resize: vertical;
      }

      textarea:focus-visible {
        outline: 2px solid var(--uui-color-focus);
      }

      @media (max-width: 700px) {
        .fields li {
          grid-template-columns: minmax(0, 1fr);
        }
      }
    `,
  ];
}

export default ContentStudioBlockSettingsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-block-settings": ContentStudioBlockSettingsElement;
  }
}
