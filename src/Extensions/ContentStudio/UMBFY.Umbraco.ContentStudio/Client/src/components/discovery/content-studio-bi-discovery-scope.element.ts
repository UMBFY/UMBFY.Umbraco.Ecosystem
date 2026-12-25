import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { discoveryScopeLabel } from "./discovery-display.helpers.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";

@customElement("umbfy-content-studio-bi-discovery-scope")
export class ContentStudioBiDiscoveryScopeElement extends UmbLitElement {
  @property({ attribute: false }) availableScopes: string[] = [];
  @property({ attribute: false }) selectedScopes: Set<string> = new Set();
  @property({ type: Boolean }) disabled = false;

  #fire(name: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true, composed: true }));
  }

  #allSelected(): boolean {
    return this.availableScopes.length > 0 && this.availableScopes.every((s) => this.selectedScopes.has(s));
  }

  override render() {
    if (!this.availableScopes.length) {
      return html`<p class="meta" role="status">${this.localize.term("contentStudio_biDiscoveryScopesLoading")}</p>`;
    }
    return html`
      <section class="panel">
        <h3>${this.localize.term("contentStudio_biDiscoveryScopes")}</h3>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryScopesHint")}</p>
        <label class="check">
          <uui-checkbox
            .checked=${this.#allSelected()}
            .disabled=${this.disabled}
            @change=${(e: Event) => this.#fire("umbfy-bi-discovery-scope-select-all", { checked: (e.target as HTMLInputElement).checked })}
            >${this.localize.term("contentStudio_biDiscoverySelectAll")}</uui-checkbox
          >
        </label>
        <div class="scope-grid">
          ${this.availableScopes.map(
            (scope) => html`<label class="check">
              <uui-checkbox
                .checked=${this.selectedScopes.has(scope)}
                .disabled=${this.disabled}
                @change=${(e: Event) =>
                  this.#fire("umbfy-bi-discovery-scope-toggle", {
                    scope,
                    checked: (e.target as HTMLInputElement).checked,
                  })}
                >${discoveryScopeLabel((t) => this.localize.term(t), scope)}</uui-checkbox
              >
            </label>`,
          )}
        </div>
        ${!this.selectedScopes.size
          ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biDiscoveryScopeRequired")}</p>`
          : nothing}
      </section>
    `;
  }

  static override styles = [discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-scope": ContentStudioBiDiscoveryScopeElement;
  }
}