import { html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";
import { choiceOptions, isKnownChoice, type ChoiceOption } from "../shared/choice.js";

const CUSTOM = "__custom__";

/**
 * UMBFY Choice (SK-08.12): a dropdown that stores a plain string, so it can replace a Textstring without touching
 * stored values. Configuration: `items` ("value|Label" list) and `allowCustom` (an "Other…" text box; older
 * free-text values stay editable either way).
 */
@customElement("umbfy-sk-choice")
export class UmbfySkChoiceElement extends UmbLitElement {
  @property()
  public value?: string;

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._options = choiceOptions(config?.getValueByAlias<unknown>("items"));
    this._allowCustom = config?.getValueByAlias<boolean>("allowCustom") === true;
  }

  @state() private _options: ChoiceOption[] = [];
  @state() private _allowCustom = false;
  @state() private _customMode = false;

  #set(value: string | undefined): void {
    if (this.readonly) return;
    this.value = value?.trim() ? value.trim() : undefined;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #onSelect(e: Event): void {
    const selected = (e.target as HTMLSelectElement).value;
    if (selected === CUSTOM) {
      this._customMode = true;
      return;
    }

    this._customMode = false;
    this.#set(selected || undefined);
  }

  override render() {
    const known = isKnownChoice(this._options, this.value);
    const custom = this._customMode || (!!this.value && !known);
    return html`
      <div class="sk-editor">
        <select class="sk-select" aria-label="Choose a value" ?disabled=${this.readonly} @change=${(e: Event) => this.#onSelect(e)}>
          <option value="" ?selected=${!this.value && !custom}>— Not set —</option>
          ${this._options.map((o) => html`<option value=${o.value} ?selected=${o.value === this.value}>${o.label}</option>`)}
          ${this._allowCustom || custom ? html`<option value=${CUSTOM} ?selected=${custom}>Other…</option>` : nothing}
        </select>
        ${custom
          ? html`<input class="sk-input" type="text" maxlength="60" aria-label="Custom value" ?readonly=${this.readonly}
              .value=${known ? "" : this.value ?? ""} @change=${(e: Event) => this.#set((e.target as HTMLInputElement).value)} />`
          : nothing}
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkChoiceElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-choice": UmbfySkChoiceElement;
  }
}
