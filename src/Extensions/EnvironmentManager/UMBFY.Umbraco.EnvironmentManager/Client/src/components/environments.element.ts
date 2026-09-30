import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";

@customElement("umbfy-environment-manager-environments")
export class UmbfyEnvironmentManagerEnvironmentsElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _items: EnvironmentDto[] = [];

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      const result = await fetchEnvironments(
        async () => auth.getOpenApiConfiguration(),
        this.#abort.signal,
      );
      this._items = result.items;
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._items = [];
    } finally {
      this._loading = false;
    }
  }

  override render() {
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_environmentsTitle")}</h1>
          <p>${this.localize.term("environmentManager_environmentsSubtitle")}</p>
        </header>
        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_environmentsLoading")}</p>`
          : this._error
            ? html`<p class="muted">${this.localize.term("environmentManager_environmentsError")}</p>`
            : this._items.length === 0
              ? html`
                  <div class="empty">
                    <strong>${this.localize.term("environmentManager_environmentsEmpty")}</strong>
                    <p>${this.localize.term("environmentManager_environmentsEmptyDetail")}</p>
                  </div>
                `
              : html`
                  <ul>
                    ${repeat(
                      this._items,
                      (item) => item.id,
                      (item) => html`
                        <li>
                          <div class="row">
                            <div>
                              <strong>${item.name}</strong>
                              <div class="meta">
                                <span>${this.localize.term("environmentManager_type")}: ${item.type}</span>
                                <span>${this.localize.term("environmentManager_identity")}: ${item.id}</span>
                              </div>
                              ${item.endpoint
                                ? html`<div class="meta">${this.localize.term("environmentManager_endpoint")}: ${item.endpoint}</div>`
                                : nothing}
                            </div>
                            <div class="badges">
                              <span>${item.isEnabled ? this.localize.term("environmentManager_enabled") : this.localize.term("environmentManager_disabled")}</span>
                              ${item.isProduction
                                ? html`<span class="prod">${this.localize.term("environmentManager_production")}</span>`
                                : nothing}
                            </div>
                          </div>
                        </li>
                      `,
                    )}
                  </ul>
                `}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      max-width: 56rem;
      display: grid;
      gap: var(--uui-size-space-5);
    }
    h1 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h3-size);
    }
    p {
      margin: 0;
      line-height: 1.5;
      color: var(--uui-color-text-alt);
    }
    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    li {
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-4);
    }
    .row {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }
    .meta {
      margin-top: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      display: grid;
      gap: 0.15rem;
    }
    .badges {
      display: grid;
      gap: var(--uui-size-space-1);
      text-align: right;
      font-size: var(--uui-type-small-size);
    }
    .prod {
      font-weight: 600;
    }
    .empty {
      display: grid;
      gap: var(--uui-size-space-2);
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
  `;
}

export default UmbfyEnvironmentManagerEnvironmentsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-environments": UmbfyEnvironmentManagerEnvironmentsElement;
  }
}
