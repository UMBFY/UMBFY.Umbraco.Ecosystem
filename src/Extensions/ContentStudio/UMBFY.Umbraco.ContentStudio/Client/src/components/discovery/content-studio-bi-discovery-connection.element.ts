import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";
import { contentStudioSelectStyles, selectOptions } from "../../ui/select.js";

@customElement("umbfy-content-studio-bi-discovery-connection")
export class ContentStudioBiDiscoveryConnectionElement extends UmbLitElement {
  @property({ attribute: false }) connections: AiConnectionView[] = [];
  @property() connectionId = "";
  @property() modelId = "";
  @property({ type: Boolean }) disabled = false;
  @property({ type: Boolean }) loading = false;

  #fire(name: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true, composed: true }));
  }

  override render() {
    if (this.loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_biDiscoveryConnectionsLoading")}</span>
      </div>`;
    }
    if (!this.connections.length) {
      return html`<section class="panel" role="status">
        <h3>${this.localize.term("contentStudio_biDiscoveryConnection")}</h3>
        <p class="warn">${this.localize.term("contentStudio_biDiscoveryNoConnections")}</p>
      </section>`;
    }
    const options = this.connections.map((c) => ({
      name: `${c.displayName} (${c.providerDisplayName ?? c.providerId})`,
      value: c.id,
      selected: c.id === this.connectionId,
    }));
    const connection = this.connections.find((c) => c.id === this.connectionId);
    return html`
      <section class="panel">
        <h3>${this.localize.term("contentStudio_biDiscoveryConnection")}</h3>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryConnectionHint")}</p>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_aiStudioConnection")}</uui-label>
          <select
            aria-label=${this.localize.term("contentStudio_aiStudioConnection")}
            ?disabled=${this.disabled}
            @change=${(e: Event) => {
              const value = (e.target as HTMLSelectElement).value;
              const conn = this.connections.find((c) => c.id === value);
              this.#fire("umbfy-bi-discovery-connection-change", {
                connectionId: value,
                modelId: conn?.modelId ?? "",
              });
            }}
          >${selectOptions(options)}</select>
        </uui-form-layout-item>
        ${connection
          ? html`<p class="meta">
              ${this.localize.term("contentStudio_aiPreflightHost")}:
              <strong>${connection.endpointHost}</strong> · ${this.localize.term("contentStudio_biDiscoveryModel")}:
              <strong>${this.modelId || connection.modelId}</strong>
            </p>`
          : nothing}
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biDiscoveryModel")}</uui-label>
          <uui-input
            label=${this.localize.term("contentStudio_biDiscoveryModel")}
            .value=${this.modelId}
            ?readonly=${this.disabled}
            @input=${(e: Event) =>
              this.#fire("umbfy-bi-discovery-model-change", { modelId: (e.target as HTMLInputElement).value })}
          ></uui-input>
        </uui-form-layout-item>
      </section>
    `;
  }

  static override styles = [contentStudioSelectStyles, discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-connection": ContentStudioBiDiscoveryConnectionElement;
  }
}