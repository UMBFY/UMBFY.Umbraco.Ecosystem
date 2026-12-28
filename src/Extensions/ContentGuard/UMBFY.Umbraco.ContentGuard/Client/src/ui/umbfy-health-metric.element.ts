import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

export type UmbfyHealthMetricTone = "default" | "warning" | "danger" | "muted";

/**
 * Individual dashboard metric card.
 * Label above, large value, then the detail (docs/packages/Hub/PAGE-LAYOUT.md).
 */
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
      <div class="metric metric--${this.tone}" role="group" aria-label=${`${this.label}: ${this.value}`}>
        <span class="label">${this.label}</span>
        <span class="value">${this.value}</span>
        ${this.detail ? html`<span class="detail">${this.detail}</span>` : nothing}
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
      gap: var(--uui-size-space-2);
      height: 100%;
      padding: var(--uui-size-space-4) var(--uui-size-space-5);
      border: 1px solid var(--uui-color-divider-standalone);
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

    .metric--muted .value {
      color: var(--uui-color-text-alt);
    }

    .label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
      line-height: 1.25;
    }

    .value {
      font-size: var(--uui-type-h3-size, 1.75rem);
      font-weight: 700;
      color: var(--uui-color-text);
      line-height: 1;
      font-variant-numeric: tabular-nums;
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
