import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { AiModelOption } from "../../api/content-studio-ai-connections.api.js";
import {
  formatModelPrice,
  modelIsLimited,
  modelMatchesPrice,
  modelSuits,
  searchModels,
  type ModelPriceFilter,
  type ModelPurpose,
} from "./model-picker.helpers.js";

const FILTERS: Array<{ value: ModelPriceFilter; term: string }> = [
  { value: "all", term: "contentStudio_modelFilterAll" },
  { value: "free", term: "contentStudio_modelFilterFree" },
  { value: "paid", term: "contentStudio_modelFilterPaid" },
];

/** One choice from the models of an AI service, with search, price labels and an own model id. */
@customElement("umbfy-content-studio-model-picker")
export class ContentStudioModelPickerElement extends UmbLitElement {
  @property({ attribute: false })
  models: AiModelOption[] = [];

  @property()
  value = "";

  @property()
  purpose: ModelPurpose = "text";

  @property()
  label = "";

  @property({ type: Boolean })
  disabled = false;

  @state() private _search = "";
  @state() private _filter: ModelPriceFilter = "all";
  @state() private _showOther = false;
  @state() private _typing = false;

  /** The model in use when the list opened. It stays on top, so that rows do not move under the pointer. */
  #current = "";

  override willUpdate(changed: Map<PropertyKey, unknown>): void {
    if (changed.has("models")) this.#current = this.value;
  }

  #choose(value: string) {
    this.value = value;
    this.dispatchEvent(new CustomEvent<string>("umbfy-model-change", { detail: value }));
  }

  #renderBilling(model: AiModelOption) {
    switch (model.billing) {
      case "Free":
        return html`<span class="tag free">${this.localize.term("contentStudio_modelFree")}</span>`;
      case "OwnServer":
        return html`<span class="tag free">${this.localize.term("contentStudio_modelOwnServer")}</span>`;
      case "Paid":
        return html`<span class="tag paid">${this.localize.term("contentStudio_modelPaid")}</span>`;
      default:
        return html`<span class="tag">${this.localize.term("contentStudio_modelPriceUnknown")}</span>`;
    }
  }

  #renderModel(model: AiModelOption) {
    const price = model.price;
    return html`<label class="model">
      <input
        type="radio"
        name="model"
        .value=${model.modelId}
        .checked=${model.modelId === this.value}
        ?disabled=${this.disabled}
        @change=${() => this.#choose(model.modelId)} />
      <span class="name">
        <strong>${model.displayName}</strong>
        ${model.displayName === model.modelId ? nothing : html`<small>${model.modelId}</small>`}
        ${price
          ? html`<small
              >${this.localize.term(
                "contentStudio_modelPrice",
                formatModelPrice(price.inputPerMillion, price.currency, this.localize.lang()),
                formatModelPrice(price.outputPerMillion, price.currency, this.localize.lang()),
              )}</small
            >`
          : nothing}
        ${modelIsLimited(model, this.purpose)
          ? html`<small class="limited">${this.localize.term("contentStudio_modelLimited")}</small>`
          : nothing}
      </span>
      ${this.#renderBilling(model)}
    </label>`;
  }

  #renderHint(selected: AiModelOption | undefined, offered: AiModelOption[]) {
    if (selected?.billing === "Free")
      return html`<p class="hint" data-testid="cs-model-free-hint">${this.localize.term("contentStudio_modelFreeHint")}</p>`;
    if (selected?.billing === "Paid" && !selected.price)
      return html`<p class="hint">${this.localize.term("contentStudio_modelPaidHint")}</p>`;
    return offered.length && offered.every((model) => model.billing === "Unknown")
      ? html`<p class="hint">${this.localize.term("contentStudio_modelUnknownHint")}</p>`
      : nothing;
  }

  #renderTyped() {
    return html`<uui-input
        label=${this.localize.term("contentStudio_modelTypeLabel")}
        data-testid="cs-model-typed"
        .value=${this.value}
        ?disabled=${this.disabled}
        @input=${(e: Event) => this.#choose(String((e.target as HTMLInputElement).value).trim())}></uui-input>
      <p class="hint">${this.localize.term("contentStudio_modelTypeHelp")}</p>`;
  }

  #renderList(offered: AiModelOption[], others: number) {
    const found = searchModels(offered, this._search, this.#current);
    const shown = found.filter((model) => modelMatchesPrice(model, this._filter));
    return html`
      <div class="tools">
        <uui-input
          type="search"
          label=${this.localize.term("contentStudio_modelSearch")}
          placeholder=${this.localize.term("contentStudio_modelSearch")}
          data-testid="cs-model-search"
          .value=${this._search}
          @input=${(e: Event) => (this._search = String((e.target as HTMLInputElement).value))}></uui-input>
        <div class="filters" role="group" aria-label=${this.localize.term("contentStudio_modelFilter")}>
          ${FILTERS.map(
            ({ value, term }) => html`<button
              type="button"
              data-testid=${`cs-model-filter-${value}`}
              aria-pressed=${this._filter === value ? "true" : "false"}
              @click=${() => (this._filter = value)}>
              ${this.localize.term(term)} (${found.filter((model) => modelMatchesPrice(model, value)).length})
            </button>`,
          )}
        </div>
      </div>
      <div class="list" role="radiogroup" aria-label=${this.label} data-testid="cs-model-list">
        ${this.purpose === "image" && !this._search && this._filter === "all"
          ? html`<label class="model">
              <input
                type="radio"
                name="model"
                .checked=${!this.value}
                ?disabled=${this.disabled}
                @change=${() => this.#choose("")} />
              <span class="name"><strong>${this.localize.term("contentStudio_modelNoPictures")}</strong></span>
            </label>`
          : nothing}
        ${shown.map((model) => this.#renderModel(model))}
        ${shown.length
          ? nothing
          : html`<p class="empty" role="status">
              ${this.localize.term(
                this._filter === "free" && !this._search ? "contentStudio_modelNoneFree" : "contentStudio_modelNoneFound",
              )}
            </p>`}
      </div>
      ${others
        ? html`<uui-button look="placeholder" compact @click=${() => (this._showOther = !this._showOther)}
            >${this._showOther
              ? this.localize.term("contentStudio_modelHideOther")
              : this.localize.term("contentStudio_modelShowOther", String(others))}</uui-button
          >`
        : nothing}
    `;
  }

  override render() {
    const suitable = this.models.filter((model) => modelSuits(model, this.purpose));
    const offered = this._showOther ? this.models : suitable;
    const selected = this.models.find((model) => model.modelId === this.value);
    const typing = this._typing || !this.models.length;
    return html`
      <div class="head">
        <strong>${this.label}</strong>
        <span data-testid="cs-model-current"
          >${this.value ||
          this.localize.term(this.purpose === "image" ? "contentStudio_modelNoPictures" : "contentStudio_modelNoneChosen")}</span
        >
      </div>
      ${typing ? this.#renderTyped() : this.#renderList(offered, this.models.length - suitable.length)}
      ${this.#renderHint(selected, typing ? [] : offered)}
      ${this.models.length
        ? html`<uui-button look="placeholder" compact data-testid="cs-model-type" @click=${() => (this._typing = !typing)}
            >${this.localize.term(typing ? "contentStudio_modelBackToList" : "contentStudio_modelTypeStart")}</uui-button
          >`
        : nothing}
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: grid;
        gap: var(--uui-size-space-3);
        justify-items: start;
      }
      .head {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
      }
      .head span {
        color: var(--uui-color-text-alt);
        overflow-wrap: anywhere;
      }
      .tools {
        align-items: center;
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        justify-self: stretch;
      }
      .tools uui-input {
        flex: 1 1 14rem;
      }
      .filters {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        display: flex;
        overflow: hidden;
      }
      .filters button {
        background: var(--uui-color-surface);
        border: 0;
        color: inherit;
        cursor: pointer;
        font: inherit;
        padding: var(--uui-size-space-2) var(--uui-size-space-4);
      }
      .filters button + button {
        border-left: 1px solid var(--uui-color-border);
      }
      .filters button[aria-pressed="true"] {
        background: var(--uui-color-selected);
        color: var(--uui-color-selected-contrast);
      }
      .filters button:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
      }
      .list {
        background: var(--uui-color-surface);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        justify-self: stretch;
        max-height: 19rem;
        overflow-y: auto;
      }
      .model {
        align-items: center;
        cursor: pointer;
        display: grid;
        gap: var(--uui-size-space-3);
        grid-template-columns: auto minmax(0, 1fr) auto;
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
      }
      .model + .model {
        border-top: 1px solid var(--uui-color-divider);
      }
      .model:hover,
      .model:has(input:checked) {
        background: var(--uui-color-surface-emphasis);
      }
      .name {
        display: grid;
        overflow-wrap: anywhere;
      }
      small,
      .hint {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }
      .hint,
      .empty {
        margin: 0;
      }
      .empty {
        padding: var(--uui-size-space-4);
      }
      .tag {
        border: 1px solid var(--uui-color-border);
        border-radius: 999px;
        font-size: var(--uui-type-small-size);
        padding: 0 var(--uui-size-space-3);
        white-space: nowrap;
      }
      .tag.free {
        border-color: var(--uui-color-positive);
      }
      .tag.paid {
        background: var(--uui-color-surface-alt);
      }
      uui-input {
        justify-self: stretch;
        width: 100%;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-model-picker": ContentStudioModelPickerElement;
  }
}
