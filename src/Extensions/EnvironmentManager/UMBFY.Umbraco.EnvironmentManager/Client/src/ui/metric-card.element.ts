import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-em-metric-card")
export class UmbfyEmMetricCardElement extends UmbLitElement {
  @property({ type: String })
  label = "";

  @property({ type: String })
  value = "";

  @property({ type: String })
  meta = "";

  @property({ type: Boolean })
  warn = false;

  override render() {
    return html`
      <article class="card" data-warn=${this.warn ? "true" : "false"}>
        <span class="label">${this.label}</span>
        <span class="value">${this.value}</span>
        ${this.meta ? html`<span class="meta ${this.warn ? "warn" : ""}">${this.meta}</span>` : nothing}
        <slot></slot>
      </article>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      min-width: 0;
    }

    .card {
      display: grid;
      gap: 0.25rem;
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface, transparent);
      min-height: 5.5rem;
    }

    .card[data-warn="true"] {
      border-color: color-mix(in srgb, var(--uui-color-warning) 50%, var(--uui-color-border));
    }

    .label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .value {
      font-size: var(--uui-type-h3-size);
      font-weight: 650;
      line-height: 1.1;
    }

    .meta {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .meta.warn {
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-metric-card": UmbfyEmMetricCardElement;
  }
}
