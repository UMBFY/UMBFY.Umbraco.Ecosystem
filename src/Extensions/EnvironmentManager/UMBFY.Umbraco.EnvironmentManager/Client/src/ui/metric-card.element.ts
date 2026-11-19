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

  @property({ type: String })
  href = "";

  @property({ type: String })
  icon = "";

  @property({ type: Boolean })
  warn = false;

  override render() {
    const body = html`
      <span class="icon-wrap" aria-hidden="true">
        <umb-icon name=${this.icon || "icon-info"}></umb-icon>
      </span>
      <span class="label">${this.label}</span>
      <span class="value">${this.value}</span>
      ${this.meta ? html`<span class="meta ${this.warn ? "warn" : ""}">${this.meta}</span>` : nothing}
    `;

    return this.href
      ? html`<a class="card" data-warn=${this.warn ? "true" : "false"} href=${this.href}>${body}</a>`
      : html`<article class="card" data-warn=${this.warn ? "true" : "false"}>${body}</article>`;
  }

  static override styles = css`
    :host {
      display: block;
      min-width: 0;
    }

    .card {
      display: grid;
      gap: 0.3rem;
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: calc(var(--uui-border-radius) + 2px);
      background: var(--uui-color-surface, transparent);
      min-height: 7rem;
      text-decoration: none;
      color: inherit;
      transition: border-color 0.15s ease;
    }

    a.card:hover,
    a.card:focus-visible {
      border-color: var(--uui-color-border-emphasis);
      outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
      outline-offset: 1px;
    }

    .card[data-warn="true"] {
      border-color: color-mix(in srgb, var(--uui-color-warning) 45%, var(--uui-color-border));
    }

    /*
     * The glyph used --uui-color-current at 12% alpha. In the Umbraco theme that is a pale
     * accent, so on a white card the icon read as a rendering artefact rather than an icon.
     * Neutral chip, full-strength glyph; the accent is kept for the warning state only.
     */
    .icon-wrap {
      width: 2rem;
      height: 2rem;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt, #f3f3f5);
      border: 1px solid var(--uui-color-border);
      color: var(--uui-color-text);
      font-size: 1rem;
      margin-bottom: 0.25rem;
    }

    .card[data-warn="true"] .icon-wrap {
      background: color-mix(in srgb, var(--uui-color-warning) 18%, transparent);
      border-color: color-mix(in srgb, var(--uui-color-warning) 45%, var(--uui-color-border));
      color: var(--uui-color-warning-standalone, var(--uui-color-text));
    }

    .label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }

    .value {
      font-size: var(--uui-type-h3-size);
      font-weight: 700;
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
