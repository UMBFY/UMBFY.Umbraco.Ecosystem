import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal, UMB_DISCARD_CHANGES_MODAL } from "@umbraco-cms/backoffice/modal";
import type { BusinessCultureOverrideView } from "../../api/content-studio-business-profiles.api.js";
import type { ContentStudioLanguage } from "../../api/content-studio-languages.js";
import { LANGUAGE_FIELDS, ownLanguageFields, readValue, writeValue, type ProfileDocuments, type ProfileField } from "./business-profile-steps.js";
import "../../ui/content-studio-sidebar.element.js";
import "./content-studio-profile-field.element.js";

export interface ProfileLanguageSaveDetail {
  culture: string;
  /** The changed texts by path. An empty text means: use the text of the profile again. */
  values: Record<string, string | string[] | null>;
}

/** The texts that sound different in another language. Everything left empty follows the profile. */
@customElement("umbfy-content-studio-profile-languages")
export class ContentStudioProfileLanguagesElement extends UmbLitElement {
  @property({ attribute: false }) documents?: ProfileDocuments;
  @property({ attribute: false }) versions: BusinessCultureOverrideView[] = [];
  @property({ attribute: false }) languages: ContentStudioLanguage[] = [];
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) busy = false;
  @state() private _open = "";
  @state() private _draft?: Pick<BusinessCultureOverrideView, "business" | "brand">;
  @state() private _changed = new Set<string>();

  /** True while a language has texts that are not saved yet. */
  get dirty(): boolean {
    return this._changed.size > 0;
  }

  /** Called by the form once the server has stored the texts. */
  close(): void {
    this._open = "";
    this._draft = undefined;
    this._changed = new Set();
  }

  /** The same question Umbraco asks on a document, because closing would lose the texts. */
  async #leave(): Promise<void> {
    if (this.dirty) {
      try {
        await umbOpenModal(this, UMB_DISCARD_CHANGES_MODAL);
      } catch {
        return;
      }
    }
    this.close();
  }

  #edit(culture: string): void {
    const version = this.versions.find((v) => v.culture === culture);
    this._open = culture;
    this._draft = { business: version?.business ?? {}, brand: version?.brand ?? {} };
    this._changed = new Set();
  }

  #save(): void {
    const draft = this._draft;
    if (!draft) return;
    const values = Object.fromEntries([...this._changed].map((path) => [path, readValue(draft, path) as string | string[] | null]));
    this.dispatchEvent(new CustomEvent<ProfileLanguageSaveDetail>("profile-language-save", { detail: { culture: this._open, values } }));
  }

  #reset(culture: string): void {
    this.dispatchEvent(new CustomEvent("profile-language-reset", { detail: { culture } }));
  }

  /** Languages of Umbraco, and languages that were removed there but still have texts here. */
  #rows(): { culture: string; name: string; isDefault: boolean; version?: BusinessCultureOverrideView }[] {
    const known = new Map(this.languages.map((l) => [l.isoCode, l]));
    const cultures = new Set([...known.keys(), ...this.versions.map((v) => v.culture)]);
    return [...cultures].map((culture) => ({
      culture,
      name: known.get(culture)?.name ?? culture,
      isDefault: !!known.get(culture)?.isDefault,
      version: this.versions.find((v) => v.culture === culture),
    }));
  }

  override render() {
    const rows = this.#rows();
    if (rows.length < 2 && !this.versions.length) {
      return html`<p class="muted">${this.localize.term("contentStudio_bpLanguagesOne")}</p>`;
    }
    return html`<ul>
      ${rows.map((row) => {
        const own = row.version ? ownLanguageFields(row.version).length : 0;
        const open = this._open === row.culture;
        // The default language is the profile itself; it is only listed as a version when older data made one.
        const editable = !this.readonly && (!row.isDefault || own > 0);
        return html`<li>
          <div class="row">
            <span>
              <strong>${row.name}</strong>
              <span class="muted"
                >${own
                  ? this.localize.term("contentStudio_bpLanguageOwn", own)
                  : this.localize.term(row.isDefault ? "contentStudio_bpLanguageDefault" : "contentStudio_bpLanguageSame")}</span
              >
            </span>
            ${editable
              ? html`<uui-button
                  look="secondary"
                  label=${this.localize.term(own ? "contentStudio_bpLanguageChange" : "contentStudio_bpLanguageAdd", row.name)}
                  ?disabled=${this.busy || this.dirty}
                  @click=${() => this.#edit(row.culture)}
                ></uui-button>`
              : nothing}
          </div>
          ${open ? this.#renderForm(row.culture, row.name, own > 0) : nothing}
        </li>`;
      })}
    </ul>`;
  }

  #fields(): ProfileField[] {
    const extra = this._draft ? ownLanguageFields(this._draft).filter((f) => !LANGUAGE_FIELDS.includes(f)) : [];
    return [...LANGUAGE_FIELDS, ...extra];
  }

  #renderForm(culture: string, name: string, hasVersion: boolean) {
    return html`<umbfy-content-studio-sidebar .headline=${name} @sidebar-close=${() => void this.#leave()}><uui-box>
      <p class="muted">${this.localize.term("contentStudio_bpLanguageFormHint")}</p>
      ${this.#fields().map((field) => {
        const fallback = this.documents ? readValue(this.documents, field.path) : "";
        return html`<umbfy-content-studio-profile-field
          .field=${field}
          .value=${readValue(this._draft ?? {}, field.path)}
          .fallback=${typeof fallback === "string" ? fallback : ""}
          @profile-field-change=${(e: CustomEvent<{ path: string; value: unknown }>) => {
            this._draft = writeValue(this._draft ?? {}, e.detail.path, e.detail.value);
            this._changed = new Set(this._changed).add(e.detail.path);
          }}
        ></umbfy-content-studio-profile-field>`;
      })}
      </uui-box>
      ${hasVersion
        ? html`<uui-button
            slot="actions"
            look="secondary"
            label=${this.localize.term("contentStudio_bpLanguageReset")}
            ?disabled=${this.busy}
            @click=${() => this.#reset(culture)}
          ></uui-button>`
        : nothing}
      <uui-button
        slot="actions"
        look="primary"
        color="positive"
        label=${this.localize.term("contentStudio_bpSave")}
        ?disabled=${this.busy || !this.dirty}
        @click=${() => this.#save()}
      ></uui-button>
    </umbfy-content-studio-sidebar>`;
  }

  static override styles = css`
    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }

    li {
      padding: var(--uui-size-space-4) 0;
      border-top: 1px solid var(--uui-color-divider-standalone);
    }

    li:first-child {
      border-top: 0;
    }

    .row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-3);
      min-height: 36px;
    }

    .muted {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .row .muted {
      display: block;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-profile-languages": ContentStudioProfileLanguagesElement;
  }
}
