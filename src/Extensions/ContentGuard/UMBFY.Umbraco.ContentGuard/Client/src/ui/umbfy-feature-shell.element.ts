import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/** The rows of a Content Guard page, one below the other. */
@customElement("umbfy-feature-shell")
export class UmbfyFeatureShellElement extends UmbLitElement {
  override render() {
    return html`
      <slot></slot>
    `;
  }

  static override styles = css`
    :host {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
      min-width: 0;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-feature-shell": UmbfyFeatureShellElement;
  }
}
