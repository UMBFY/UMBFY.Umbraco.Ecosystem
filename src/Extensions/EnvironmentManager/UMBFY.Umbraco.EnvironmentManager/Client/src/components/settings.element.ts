import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchEnvironments,
  fetchSafetyStatus,
  type EnvironmentDto,
  type EnvironmentSafetyDto,
} from "../api/environments.api.js";
import {
  createPromotionRoute,
  deletePromotionRoute,
  listPromotionRoutes,
  type PromotionRouteDto,
} from "../api/routes.api.js";
import { generateLocalCredential, type CredentialRotationDto } from "../api/credentials.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";

@customElement("umbfy-environment-manager-settings")
export class UmbfyEnvironmentManagerSettingsElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _safety?: EnvironmentSafetyDto;
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _routes: PromotionRouteDto[] = [];
  @state() private _routeSource = "";
  @state() private _routeTarget = "";
  @state() private _busy = false;
  @state() private _message = "";
  @state() private _localSecret?: CredentialRotationDto;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(
    run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>,
  ): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }
    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    try {
      const signal = this.#abort.signal;
      const [safety, envs, routes] = await this.#withAuth(async (getConfig) =>
        Promise.all([
          fetchSafetyStatus(getConfig, signal),
          fetchEnvironments(getConfig, signal),
          listPromotionRoutes(getConfig, signal),
        ]),
      );
      this._safety = safety;
      this._envs = envs.items;
      this._routes = routes;
      if (envs.items.length >= 2) {
        this._routeSource = envs.items[0].id;
        this._routeTarget = envs.items[1].id;
      }
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  #envName(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  async #addRoute(): Promise<void> {
    if (!this._routeSource || !this._routeTarget || this._routeSource === this._routeTarget) {
      this._message = this.localize.term("environmentManager_bootstrapSelectBoth");
      return;
    }
    this._busy = true;
    this._message = "";
    try {
      const route = await this.#withAuth((getConfig) =>
        createPromotionRoute(getConfig, {
          sourceEnvironmentId: this._routeSource,
          targetEnvironmentId: this._routeTarget,
        }),
      );
      this._routes = [...this._routes, route];
    } catch (err) {
      this._message = err instanceof Error ? err.message : this.localize.term("environmentManager_settingsError");
    } finally {
      this._busy = false;
    }
  }

  async #deleteRoute(id: string): Promise<void> {
    if (!globalThis.confirm(this.localize.term("environmentManager_settingsRoutesDeleteConfirm"))) {
      return;
    }
    this._busy = true;
    try {
      await this.#withAuth((getConfig) => deletePromotionRoute(getConfig, id));
      this._routes = this._routes.filter((r) => r.id !== id);
    } catch (err) {
      this._message = err instanceof Error ? err.message : this.localize.term("environmentManager_settingsError");
    } finally {
      this._busy = false;
    }
  }

  async #generateLocal(): Promise<void> {
    this._busy = true;
    this._message = "";
    try {
      this._localSecret = await this.#withAuth((getConfig) => generateLocalCredential(getConfig));
    } catch (err) {
      this._message = err instanceof Error ? err.message : this.localize.term("environmentManager_credentialsError");
    } finally {
      this._busy = false;
    }
  }

  override render() {
    return html`
      <section class="environment-manager-page">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_settingsTitle")}
          subtitle=${this.localize.term("environmentManager_settingsSubtitle")}
        ></umbfy-em-page-header>

        <nav class="settings-nav" aria-label="Settings shortcuts">
          <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/setup`} label=${this.localize.term("environmentManager_navSetup")}></uui-button>
          <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/bootstrap`} label=${this.localize.term("environmentManager_navBootstrap")}></uui-button>
          <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/licensing`} label=${this.localize.term("environmentManager_navLicensing")}></uui-button>
        </nav>

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_settingsLoading")}</p>`
          : this._error
            ? html`<p class="em-error">${this.localize.term("environmentManager_settingsError")}</p>`
            : html`
                <section class="panel">
                  <strong>${this.localize.term("environmentManager_settingsRemoteAccess")}</strong>
                  <p>${this.localize.term("environmentManager_safetyDenied")}</p>
                  <p>${this._safety?.denialReason ?? this.localize.term("environmentManager_overviewBody")}</p>
                  <p class="pipeline">${this._safety?.pipeline ?? this.localize.term("environmentManager_safetyPipeline")}</p>
                </section>

                <section class="panel">
                  <strong>${this.localize.term("environmentManager_settingsLocalIdentity")}</strong>
                  <p>${this.localize.term("environmentManager_settingsLocalIdentityHint")}</p>
                  ${this._envs.filter((e) => e.type === "Local").map(
                    (e) =>
                      html`<p class="mono">
                        ${this.localize.term("environmentManager_identity")}: ${e.id}
                        ${e.verifiedRemoteIdentity ? ` · ${e.verifiedRemoteIdentity}` : ""}
                        ${e.expectedRemoteIdentity ? ` · expected ${e.expectedRemoteIdentity}` : ""}
                      </p>`,
                  )}
                </section>

                <section class="panel">
                  <strong>${this.localize.term("environmentManager_settingsRoutes")}</strong>
                  ${this._routes.length === 0
                    ? html`<p class="muted">${this.localize.term("environmentManager_settingsRoutesEmpty")}</p>`
                    : html`
                        <ul>
                          ${this._routes.map(
                            (r) => html`
                              <li class="row">
                                <span
                                  >${this.#envName(r.sourceEnvironmentId)} → ${this.#envName(r.targetEnvironmentId)}
                                  ${r.isEnabled ? "" : `(${this.localize.term("environmentManager_disabled")})`}</span
                                >
                                <uui-button
                                  look="danger"
                                  .disabled=${this._busy}
                                  label=${this.localize.term("environmentManager_settingsRoutesDelete")}
                                  @click=${() => this.#deleteRoute(r.id)}
                                ></uui-button>
                              </li>
                            `,
                          )}
                        </ul>
                      `}
                  <div class="form">
                    <label>
                      <span>${this.localize.term("environmentManager_setupSource")}</span>
                      <select .value=${this._routeSource} @change=${(e: Event) => (this._routeSource = (e.target as HTMLSelectElement).value)}>
                        ${this._envs.map((e) => html`<option value=${e.id}>${e.name}</option>`)}
                      </select>
                    </label>
                    <label>
                      <span>${this.localize.term("environmentManager_setupTarget")}</span>
                      <select .value=${this._routeTarget} @change=${(e: Event) => (this._routeTarget = (e.target as HTMLSelectElement).value)}>
                        ${this._envs.map((e) => html`<option value=${e.id}>${e.name}</option>`)}
                      </select>
                    </label>
                    <uui-button
                      look="primary"
                      .disabled=${this._busy || this._envs.length < 2}
                      label=${this.localize.term("environmentManager_settingsRoutesAdd")}
                      @click=${() => this.#addRoute()}
                    ></uui-button>
                  </div>
                </section>

                <section class="panel">
                  <strong>${this.localize.term("environmentManager_credentialsGenerateLocal")}</strong>
                  <p>${this.localize.term("environmentManager_credentialsGenerateHint")}</p>
                  <uui-button
                    look="primary"
                    .disabled=${this._busy}
                    label=${this._busy
                      ? this.localize.term("environmentManager_credentialsBusy")
                      : this.localize.term("environmentManager_credentialsGenerateLocal")}
                    @click=${() => this.#generateLocal()}
                  ></uui-button>
                  ${this._localSecret
                    ? html`
                        <div class="secret-once">
                          <strong>${this.localize.term("environmentManager_credentialsSecretOnce")}</strong>
                          <code>${this._localSecret.plaintextSecret}</code>
                          <p class="muted">
                            ${this.localize.term("environmentManager_credentialsReference")}:
                            ${this._localSecret.credentialReference}
                          </p>
                        </div>
                      `
                    : nothing}
                </section>

                <section class="panel">
                  <p>${this.localize.term("environmentManager_settingsDiagnosticsNote")}</p>
                </section>

                ${this._message ? html`<p class="error">${this._message}</p>` : nothing}
              `}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .settings-nav {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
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

      .pipeline,
      .mono {
        font-family: var(--uui-font-family-monospace);
        font-size: var(--uui-type-small-size);
      }

      ul {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
      }

      .row {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: var(--uui-size-space-3);
      }

      .form {
        display: grid;
        gap: var(--uui-size-space-2);
        margin-top: var(--uui-size-space-2);
      }

      label {
        display: grid;
        gap: var(--uui-size-space-1);
      }

      select {
        min-height: 2.5rem;
        padding: 0.4rem 0.6rem;
      }

      .secret-once {
        display: grid;
        gap: var(--uui-size-space-2);
        margin-top: var(--uui-size-space-2);
      }

      .secret-once code {
        word-break: break-all;
        font-family: var(--uui-font-family-monospace);
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerSettingsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-settings": UmbfyEnvironmentManagerSettingsElement;
  }
}
