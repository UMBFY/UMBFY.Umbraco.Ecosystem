import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  createEnvironment,
  testConnection,
  updateEnvironment,
  type ConnectionProbeDto,
  type EnvironmentUpsertDto,
} from "../api/environments.api.js";
import type {
  EnvironmentFormModalData,
  EnvironmentFormModalValue,
} from "./environment-form.modal.token.js";
import "../ui/status-badge.element.js";

const ENV_TYPES = [
  "Local",
  "Development",
  "Testing",
  "Staging",
  "Production",
  "QA",
  "UAT",
  "PreProduction",
  "DisasterRecovery",
  "Preview",
  "Custom",
] as const;

@customElement("umbfy-em-environment-form-modal")
export class UmbfyEmEnvironmentFormModalElement extends UmbModalBaseElement<
  EnvironmentFormModalData,
  EnvironmentFormModalValue
> {
  @state() private _name = "";
  @state() private _type = "Staging";
  @state() private _endpoint = "";
  /**
   * Pairing is the way environments get connected, so a hand-made one starts with no credential.
   *
   * This defaulted to "ApiKey", which made the API key field required: opening the form and
   * pressing Save produced "API key is required for remote ApiKey authentication." before the
   * operator had done anything wrong. The key, when there is one, comes from the other
   * environment's share code rather than being typed.
   */
  @state() private _authenticationType = "None";
  @state() private _expectedRemoteIdentity = "";
  @state() private _apiKey = "";
  @state() private _isEnabled = true;
  @state() private _saving = false;
  @state() private _testing = false;
  @state() private _error = "";
  @state() private _probe?: ConnectionProbeDto;

  override connectedCallback(): void {
    super.connectedCallback();
    const env = this.data?.environment;
    if (env) {
      this._name = env.name;
      this._type = env.type;
      this._endpoint = env.endpoint ?? "";
      this._authenticationType = env.authenticationType || "None";
      this._expectedRemoteIdentity = env.expectedRemoteIdentity ?? "";
      this._isEnabled = env.isEnabled;
    } else if (this.data?.mode === "create") {
      this._type = "Staging";
      this._authenticationType = "None";
    }
  }

  #body(): EnvironmentUpsertDto {
    return {
      id: this.data?.environment?.id,
      name: this._name.trim(),
      type: this._type,
      endpoint: this._endpoint.trim() || undefined,
      isEnabled: this._isEnabled,
      authenticationType: this._authenticationType,
      expectedRemoteIdentity: this._expectedRemoteIdentity.trim() || undefined,
      apiKey: this._apiKey.trim() || undefined,
    };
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

  async #onSave(): Promise<void> {
    if (!this._name.trim()) {
      this._error = "Display name is required.";
      return;
    }
    if (this._authenticationType === "ApiKey" && this.data?.mode === "create" && !this._apiKey.trim()) {
      this._error = "API key is required for remote ApiKey authentication.";
      return;
    }
    this._saving = true;
    this._error = "";
    try {
      const body = this.#body();
      const saved = await this.#withAuth((getConfig) =>
        this.data?.mode === "edit" && this.data.environment
          ? updateEnvironment(getConfig, this.data.environment.id, body)
          : createEnvironment(getConfig, body),
      );
      this.value = { saved: true, environmentId: saved.id };
      this._apiKey = "";
      this.modalContext?.submit();
    } catch (err) {
      this._error = err instanceof Error ? err.message : "Unable to save environment.";
    } finally {
      this._saving = false;
    }
  }

  async #onTest(): Promise<void> {
    if (!this.data?.environment?.id) {
      this._error = "Save the environment before testing the connection.";
      return;
    }
    this._testing = true;
    this._error = "";
    try {
      this._probe = await this.#withAuth((getConfig) => testConnection(getConfig, this.data!.environment!.id));
    } catch (err) {
      this._error = err instanceof Error ? err.message : "Connection test failed.";
    } finally {
      this._testing = false;
    }
  }

  #onCancel(): void {
    this._apiKey = "";
    this.modalContext?.reject();
  }

  override render() {
    const title = this.data?.mode === "edit" ? "Edit environment" : "Add environment";
    return html`
      <umb-body-layout headline=${title}>
        <uui-box>
          <div class="form">
            <label>
              <span>Display name</span>
              <uui-input
                .value=${this._name}
                @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
                label="Display name"
              ></uui-input>
            </label>
            <label>
              <span>Environment type</span>
              <select .value=${this._type} @change=${(e: Event) => (this._type = (e.target as HTMLSelectElement).value)}>
                ${ENV_TYPES.map((t) => html`<option value=${t}>${t}</option>`)}
              </select>
            </label>
            <label>
              <span>Endpoint URL</span>
              <uui-input
                .value=${this._endpoint}
                @input=${(e: Event) => (this._endpoint = (e.target as HTMLInputElement).value)}
                label="Endpoint URL"
                placeholder="https://staging.example"
              ></uui-input>
            </label>
            <label>
              <span>Authentication</span>
              <select
                .value=${this._authenticationType}
                @change=${(e: Event) => (this._authenticationType = (e.target as HTMLSelectElement).value)}
              >
                <option value="ApiKey">API key</option>
                <option value="None">None (local / trusted)</option>
              </select>
            </label>
            ${this._authenticationType === "ApiKey"
              ? html`
                  <label>
                    <span>API key ${this.data?.mode === "edit" ? "(leave blank to keep existing)" : ""}</span>
                    <uui-input
                      type="password"
                      .value=${this._apiKey}
                      @input=${(e: Event) => (this._apiKey = (e.target as HTMLInputElement).value)}
                      label="API key"
                      autocomplete="new-password"
                    ></uui-input>
                  </label>
                `
              : nothing}
            <label>
              <span>Expected remote identity</span>
              <uui-input
                .value=${this._expectedRemoteIdentity}
                @input=${(e: Event) => (this._expectedRemoteIdentity = (e.target as HTMLInputElement).value)}
                label="Expected remote identity"
              ></uui-input>
            </label>
            <label class="check">
              <input
                type="checkbox"
                .checked=${this._isEnabled}
                @change=${(e: Event) => (this._isEnabled = (e.target as HTMLInputElement).checked)}
              />
              <span>Enabled</span>
            </label>
            ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
            ${this._probe
              ? html`
                  <div class="probe">
                    <umbfy-em-status-badge status=${this._probe.status}></umbfy-em-status-badge>
                    <p class="meta">${this._probe.detail}</p>
                  </div>
                `
              : nothing}
          </div>
        </uui-box>

        <div slot="actions">
          <uui-button look="secondary" label="Cancel" @click=${() => this.#onCancel()}></uui-button>
          ${this.data?.environment
            ? html`<uui-button
                look="secondary"
                label=${this._testing ? "Testing…" : "Test connection"}
                ?disabled=${this._testing || this._saving}
                @click=${() => this.#onTest()}
              ></uui-button>`
            : nothing}
          <uui-button
            look="primary"
            label=${this._saving ? "Saving…" : "Save"}
            ?disabled=${this._saving}
            @click=${() => this.#onSave()}
          ></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .form {
      display: grid;
      gap: var(--uui-size-space-4);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    label.check {
      grid-template-columns: auto 1fr;
      align-items: center;
    }
    select,
    uui-input {
      width: 100%;
    }
    select {
      min-height: 2.5rem;
      padding: 0.4rem 0.6rem;
    }
    .error {
      color: var(--uui-color-danger);
      margin: 0;
    }
    .meta {
      margin: 0.35rem 0 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .probe {
      display: grid;
      gap: var(--uui-size-space-2);
    }
  `;
}

export default UmbfyEmEnvironmentFormModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-environment-form-modal": UmbfyEmEnvironmentFormModalElement;
  }
}
