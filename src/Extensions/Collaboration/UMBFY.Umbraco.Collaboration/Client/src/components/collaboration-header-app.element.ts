import { css, customElement, html } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

@customElement("umbfy-collaboration-header-app")
export class UmbfyCollaborationHeaderAppElement extends UmbLitElement {
  render() {
    return html`<span class="label">👥 Collaboration</span>`;
  }

  static styles = css`
    .label {
      font-size: var(--uui-font-size-3);
      white-space: nowrap;
    }
  `;
}

export default UmbfyCollaborationHeaderAppElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-collaboration-header-app": UmbfyCollaborationHeaderAppElement;
  }
}
