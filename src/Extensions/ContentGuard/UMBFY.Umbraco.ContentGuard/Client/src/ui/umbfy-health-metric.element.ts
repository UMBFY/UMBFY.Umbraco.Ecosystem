import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

export type UmbfyHealthMetricTone = "default" | "warning" | "danger" | "muted";

/** Compact dashboard metric tile for Content Health summaries. */
@customElement("umbfy-health-metric")
export class UmbfyHealthMetricElement extends UmbLitElement {
  @property({ type: String })
  label = "";

  @property({ type: Number })
  value = 0;

  @property({ type: String })
  tone: UmbfyHealthMetricTone = "default";

  @property({ type: String })
  detail = "";

  override render() {
    return html`
      <div class="metric metric--${this.tone}" role="group" aria-label=${this.label}>
        <span class="label">${this.label}</span>
        <span class="value">${this.value}</span>
        ${this.detail
          ? html`<span class="detail">${this.detail}</span>`
          : nothing}
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      min-width: 0;
    }

    .metric {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      height: 100%;
      min-height: 4.75rem;
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      box-sizing: border-box;
    }

    .metric--warning {
      border-color: var(--uui-color-warning);
    }

    .metric--danger {
      border-color: var(--uui-color-danger);
    }

    .metric--muted {
      opacity: 0.72;
    }

    .label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
      line-height: 1.2;
    }

    .value {
      font-size: var(--uui-type-h3-size, 1.5rem);
      font-weight: 650;
      color: var(--uui-color-text);
      line-height: 1.1;
    }

    .metric--warning .value {
      color: var(--uui-color-text);
    }

    .metric--danger .value {
      color: var(--uui-color-text);
    }

    .detail {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      line-height: 1.3;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-health-metric": UmbfyHealthMetricElement;
  }
}
