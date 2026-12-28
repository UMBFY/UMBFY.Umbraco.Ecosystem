import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { customElement, html, query } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import "../content-studio-ai-providers.element.js";
import type { ContentStudioAiDefaultsElement } from "./content-studio-ai-defaults.element.js";
import "./content-studio-ai-defaults.element.js";

/** Everything about AI services in one place: what is installed, the connections, and which model does which work. */
@customElement("umbfy-content-studio-ai-connectors")
export class ContentStudioAiConnectorsElement extends UmbLitElement {
  @query("umbfy-content-studio-ai-defaults")
  private _defaults?: ContentStudioAiDefaultsElement;

  override render() {
    return html`<div class="page" data-testid="cs-ai-connectors">
      ${pageHeader(
        this.localize.term("contentStudio_aiConnectorsTitle"),
        this.localize.term("contentStudio_aiConnectorsIntro"),
      )}
      <umbfy-content-studio-ai-providers
        @umbfy-ai-changed=${() => void this._defaults?.reload()}
      ></umbfy-content-studio-ai-providers>
      <umbfy-content-studio-ai-defaults></umbfy-content-studio-ai-defaults>
    </div>`;
  }

  static override styles = [UmbTextStyles, contentStudioPageStyles];
}

export default ContentStudioAiConnectorsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-connectors": ContentStudioAiConnectorsElement;
  }
}
