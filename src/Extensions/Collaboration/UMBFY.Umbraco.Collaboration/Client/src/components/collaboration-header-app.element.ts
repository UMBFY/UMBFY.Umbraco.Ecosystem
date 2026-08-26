import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  collaborationRealtimeClient,
  type CollaborationTransportClientState,
} from "../services/collaboration-realtime.client.js";

@customElement("umbfy-collaboration-header-app")
export class UmbfyCollaborationHeaderAppElement extends UmbLitElement {
  @state()
  private _transportState: CollaborationTransportClientState = "Disconnected";

  #unsubscribe?: () => void;

  connectedCallback(): void {
    super.connectedCallback();
    this.#unsubscribe = collaborationRealtimeClient.onStateChange((state) => {
      this._transportState = state;
    });
  }

  disconnectedCallback(): void {
    this.#unsubscribe?.();
    this.#unsubscribe = undefined;
    super.disconnectedCallback();
  }

  render() {
    return html`
      <span class="label" title=${`Transport: ${this._transportState}`}>
        👥 Collaboration · ${this._transportState}
      </span>
    `;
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
