import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchHubSummary, type HubSummaryDto } from "../api/hub.api.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";

@customElement("umbfy-hub-about")
export class UmbfyHubAboutElement extends UmbLitElement {
  @state()
  private _summary?: HubSummaryDto;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #load(): Promise<void> {
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        return;
      }
      this._summary = await fetchHubSummary(async () => auth.getOpenApiConfiguration());
    } catch {
      this._summary = undefined;
    }
  }

  override render() {
    return html`
      <div class="page">
        <umbfy-hub-header
          title=${this.localize.term("umbfyHub_navAbout")}
          subtitle=${this.localize.term("umbfyHub_aboutBody")}
        ></umbfy-hub-header>
        <uui-box>
          <p>${this.localize.term("umbfyHub_aboutBody")}</p>
          ${this._summary
            ? html`<p>
                <strong>${this.localize.term("umbfyHub_summaryHubVersion")}:</strong>
                ${this._summary.hubVersion}
              </p>`
            : html``}
        </uui-box>
        <umbfy-hub-footer></umbfy-hub-footer>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    .page {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-6);
      min-height: 100%;
    }
  `;
}

export default UmbfyHubAboutElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-about": UmbfyHubAboutElement;
  }
}
