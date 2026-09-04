import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

export type UmbfyFilterOption = { value: string; label: string };

@customElement("umbfy-filter-select")
export class UmbfyFilterSelectElement extends UmbLitElement {
  @property({ type: String })
  label = "";

  @property({ type: String })
  value = "";

  @property({ type: Boolean })
  disabled = false;

  @property({ attribute: false })
  options: UmbfyFilterOption[] = [];

  #onChange(event: Event): void {
    const next = (event.target as HTMLSelectElement).value;
    this.dispatchEvent(
      new CustomEvent("umbfy-change", {
        detail: { value: next },
        bubbles: true,
        composed: true,
      }),
    );
  }

  override render() {
    if (!this.options.length) {
      return nothing;
    }

    const selectId = `umbfy-filter-${this.label.replace(/\s+/g, "-").toLowerCase()}`;
    return html`
      <label class="field" for=${selectId}>
        <span class="label">${this.label}</span>
        <select
          id=${selectId}
          class="uui-input"
          .value=${this.value}
          ?disabled=${this.disabled}
          aria-label=${this.label}
          @change=${this.#onChange}
        >
          ${this.options.map(
            (option) =>
              html`<option value=${option.value} ?selected=${option.value === this.value}>
                ${option.label}
              </option>`,
          )}
        </select>
      </label>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .field {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      min-width: 10rem;
    }

    .label {
      color: var(--uui-color-text);
    }

    select {
      font: inherit;
      color: var(--uui-color-text);
      background: var(--uui-color-surface);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      min-height: var(--uui-size-11);
    }

    select:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: 1px;
    }

    select:disabled {
      opacity: 0.55;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-filter-select": UmbfyFilterSelectElement;
  }
}
