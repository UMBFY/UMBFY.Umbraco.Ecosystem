import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

export type UmbfyAlertTone = "positive" | "warning" | "danger" | "default";

/**
 * Semantic status/alert panel with readable contrast (color is not the only cue).
 */
@customElement("umbfy-status-alert")
export class UmbfyStatusAlertElement extends UmbLitElement {
  @property({ type: String })
  tone: UmbfyAlertTone = "default";

  @property({ type: String })
  title = "";

  @property({ type: String })
  message = "";

  override render() {
    return html`
      <div
        class="alert alert--${this.tone}"
        role=${this.tone === "danger" || this.tone === "warning" ? "alert" : "status"}
      >
        <div class="icon" aria-hidden="true">${this.#icon()}</div>
        <div class="copy">
          ${this.title ? html`<p class="title">${this.title}</p>` : nothing}
          ${this.message ? html`<p class="message">${this.message}</p>` : nothing}
          <slot></slot>
        </div>
      </div>
    `;
  }

  #icon(): string {
    switch (this.tone) {
      case "positive":
        return "✓";
      case "warning":
        return "!";
      case "danger":
        return "×";
      default:
        return "i";
    }
  }

  static override styles = css`
    :host {
      display: block;
    }

    .alert {
      display: flex;
      gap: var(--uui-size-space-3);
      align-items: flex-start;
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-left-width: 4px;
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: var(--uui-color-text);
    }

    .alert--positive {
      border-left-color: var(--uui-color-positive);
      background: var(--uui-color-positive-emphasis, var(--uui-color-surface));
    }

    .alert--warning {
      border-left-color: var(--uui-color-warning);
      background: var(--uui-color-warning-emphasis, var(--uui-color-surface));
    }

    .alert--danger {
      border-left-color: var(--uui-color-danger);
      background: var(--uui-color-danger-emphasis, var(--uui-color-surface));
    }

    .alert--default {
      border-left-color: var(--uui-color-current, var(--uui-color-interactive));
    }

    .icon {
      flex-shrink: 0;
      width: 1.5rem;
      height: 1.5rem;
      border-radius: 50%;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      font-size: 0.85rem;
      font-weight: 700;
      line-height: 1;
      color: var(--uui-color-text);
      background: var(--uui-color-surface-alt, var(--uui-color-border));
    }

    .alert--positive .icon {
      background: var(--uui-color-positive);
      color: var(--uui-color-positive-contrast, #fff);
    }

    .alert--warning .icon {
      background: var(--uui-color-warning);
      color: var(--uui-color-warning-contrast, #1a1a1a);
    }

    .alert--danger .icon {
      background: var(--uui-color-danger);
      color: var(--uui-color-danger-contrast, #fff);
    }

    .copy {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      min-width: 0;
    }

    .title {
      margin: 0;
      font-weight: 600;
      color: var(--uui-color-text);
    }

    .message {
      margin: 0;
      color: var(--uui-color-text);
      line-height: 1.4;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-status-alert": UmbfyStatusAlertElement;
  }
}
