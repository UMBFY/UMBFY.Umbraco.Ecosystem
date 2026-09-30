import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchSafetyStatus, type EnvironmentSafetyDto } from "../api/environments.api.js";

@customElement("umbfy-environment-manager-overview")
export class UmbfyEnvironmentManagerOverviewElement extends UmbLitElement {
  @state()
  private _safety?: EnvironmentSafetyDto;

  @state()
  private _error = false;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #load(): Promise<void> {
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      this._safety = await fetchSafetyStatus(async () => auth.getOpenApiConfiguration());
      this._error = false;
    } catch {
      this._error = true;
      this._safety = undefined;
    }
  }

  override render() {
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_overviewTitle")}</h1>
          <p>${this.localize.term("environmentManager_overviewSubtitle")}</p>
        </header>
        <p class="body">${this.localize.term("environmentManager_overviewBody")}</p>
        ${this._error
          ? html`<p class="muted">${this.localize.term("environmentManager_environmentsError")}</p>`
          : this._safety
            ? html`
                <div class="safety" data-testid="safety-status">
                  <strong>${this.localize.term("environmentManager_safetyDenied")}</strong>
                  <p>${this._safety.denialReason}</p>
                  <p class="pipeline">${this._safety.pipeline}</p>
                </div>
              `
            : html`<p class="muted">…</p>`}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
      color: var(--uui-color-text);
    }
    .shell {
      max-width: 52rem;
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
    }
    .body,
    .muted {
      color: var(--uui-color-text-alt);
    }
    .safety {
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
      display: grid;
      gap: var(--uui-size-space-2);
    }
    .pipeline {
      font-family: var(--uui-font-family-monospace);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfyEnvironmentManagerOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-overview": UmbfyEnvironmentManagerOverviewElement;
  }
}
