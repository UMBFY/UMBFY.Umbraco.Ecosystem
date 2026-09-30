import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchSafetyStatus, type EnvironmentSafetyDto } from "../api/environments.api.js";

@customElement("umbfy-environment-manager-settings")
export class UmbfyEnvironmentManagerSettingsElement extends UmbLitElement {
  @state()
  private _safety?: EnvironmentSafetyDto;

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
      this._safety = await fetchSafetyStatus(async () => auth.getOpenApiConfiguration());
    } catch {
      this._safety = undefined;
    }
  }

  override render() {
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_settingsTitle")}</h1>
          <p>${this.localize.term("environmentManager_settingsSubtitle")}</p>
        </header>
        <div class="panel">
          <strong>${this.localize.term("environmentManager_safetyDenied")}</strong>
          <p>${this._safety?.denialReason ?? this.localize.term("environmentManager_overviewBody")}</p>
          <p class="pipeline">${this._safety?.pipeline ?? this.localize.term("environmentManager_safetyPipeline")}</p>
        </div>
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      max-width: 48rem;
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
    .panel {
      display: grid;
      gap: var(--uui-size-space-2);
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
    }
    .pipeline {
      font-family: var(--uui-font-family-monospace);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfyEnvironmentManagerSettingsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-settings": UmbfyEnvironmentManagerSettingsElement;
  }
}
