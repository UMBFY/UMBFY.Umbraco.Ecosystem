import { customElement, html } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import "../components/requests/content-studio-request-list.element.js";

/** Everything the person asked Content Studio to do in the background. */
@customElement("umbfy-content-studio-requests-modal")
export class ContentStudioRequestsModalElement extends UmbModalBaseElement<object, undefined> {
  /** A link to a page opens behind this window. */
  #closeOnLink = (event: Event) => {
    if (event.composedPath().some((target) => target instanceof HTMLAnchorElement)) this.modalContext?.reject();
  };

  override render() {
    return html`<umb-body-layout headline=${this.localize.term("contentStudio_requestsMine")}>
      <uui-box><umbfy-content-studio-request-list @click=${this.#closeOnLink}></umbfy-content-studio-request-list></uui-box>
      <uui-button
        slot="actions"
        label=${this.localize.term("general_close")}
        @click=${() => this.modalContext?.reject()}
      ></uui-button>
    </umb-body-layout>`;
  }
}

export default ContentStudioRequestsModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-requests-modal": ContentStudioRequestsModalElement;
  }
}
