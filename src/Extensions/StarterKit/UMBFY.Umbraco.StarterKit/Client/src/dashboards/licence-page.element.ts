import { html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbfyStarterKitPageElement } from "./starter-kit-page.js";
import "./licence.element.js";

@customElement("umbfy-sk-licence-page")
export class UmbfyLicencePageElement extends UmbfyStarterKitPageElement {
  protected readonly headline = "Licence";
  protected readonly description = "What this website's plan includes, and where to add a licence key.";

  protected renderPage() {
    return html`<umbfy-sk-licence .getConfig=${this._getConfig} ?canCreate=${this._isAdmin}></umbfy-sk-licence>`;
  }
}

export default UmbfyLicencePageElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-licence-page": UmbfyLicencePageElement;
  }
}
