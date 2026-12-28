import { html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbfyStarterKitPageElement } from "./starter-kit-page.js";
import "./schema-status.element.js";

@customElement("umbfy-sk-installation-page")
export class UmbfyInstallationPageElement extends UmbfyStarterKitPageElement {
  protected readonly headline = "Installation";
  protected readonly description = "Whether the content structure matches the installed Starter Kit, and the upgrade if it does not.";

  protected renderPage() {
    return html`<umbfy-sk-schema-status .getConfig=${this._getConfig} ?canCreate=${this._isAdmin}></umbfy-sk-schema-status>`;
  }
}

export default UmbfyInstallationPageElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-installation-page": UmbfyInstallationPageElement;
  }
}
