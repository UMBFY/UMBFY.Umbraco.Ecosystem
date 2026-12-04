import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  createAiConnection,
  replaceAiCredential,
  updateAiConnection,
  type AiConnectionWriteRequest,
} from "../api/content-studio-ai-connections.api.js";
import type { ContentStudioAiProviderDto } from "../api/content-studio-ai-providers.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import type {
  AiConnectionFormModalData,
  AiConnectionFormModalValue,
} from "./ai-connection-form.modal.token.js";

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

@customElement("umbfy-content-studio-ai-connection-form-modal")
export class ContentStudioAiConnectionFormModalElement extends UmbModalBaseElement<
  AiConnectionFormModalData,
  AiConnectionFormModalValue
> {
  @state() private _providerId = "";
  @state() private _displayName = "";
  @state() private _endpointBaseUrl = "";
  @state() private _modelId = "";
  @state() private _authenticationMode = "ApiKeyHeader";
  @state() private _secret = "";
  @state() private _replaceSecret = false;
  @state() private _fieldValues: Record<string, string> = {};
  @state() private _saving = false;
  @state() private _error?: string;

  override connectedCallback(): void {
    super.connectedCallback();
    const connection = this.data?.connection;
    if (connection) {
      this._providerId = connection.providerId;
      this._displayName = connection.displayName;
      this._endpointBaseUrl = connection.endpointBaseUrl;
      this._modelId = connection.modelId;
      this._authenticationMode = connection.authenticationMode;
      this._fieldValues = { ...connection.settings };
    } else {
      const first = this.data?.providers[0];
      if (first) {
        this._providerId = first.providerId;
        this.#applyProviderDefaults(first);
      }
    }
  }

  #provider(): ContentStudioAiProviderDto | undefined {
    return this.data?.providers.find((p) => p.providerId === this._providerId);
  }

  #applyProviderDefaults(provider: ContentStudioAiProviderDto): void {
    const modes = provider.authenticationModes.filter((m) => m !== "None");
    this._authenticationMode = modes[0] ?? "None";
    const fields: Record<string, string> = {};
    for (const field of provider.configurationFields) {
      fields[field.fieldId] = this._fieldValues[field.fieldId] ?? "";
    }
    this._fieldValues = fields;
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  #needsSecret(): boolean {
    return this._authenticationMode === "ApiKeyHeader" || this._authenticationMode === "BearerToken";
  }

  async #save(): Promise<void> {
    if (this._saving) return;
    this._saving = true;
    this._error = undefined;
    try {
      const settings: Record<string, string> = {};
      for (const [key, value] of Object.entries(this._fieldValues)) {
        if (value.trim()) settings[key] = value.trim();
      }

      if (this.data?.mode === "create") {
        if (this.#needsSecret() && !this._secret.trim()) {
          this._error = this.localize.term("contentStudio_aiConnectionSecretRequired");
          return;
        }
        if (this.#needsSecret() && !this.data.keyRingAllowed) {
          this._error = this.localize.term("contentStudio_aiKeyRingBlocked");
          return;
        }
        const body: AiConnectionWriteRequest = {
          providerId: this._providerId,
          displayName: this._displayName.trim(),
          endpointBaseUrl: this._endpointBaseUrl.trim(),
          modelId: this._modelId.trim(),
          authenticationMode: this._authenticationMode,
          settings,
          siteScopeKey: EMPTY_GUID,
          enabled: true,
          secret: this.#needsSecret() ? this._secret : undefined,
        };
        await createAiConnection(() => this.#authConfig(), body);
      } else if (this.data?.connection) {
        const connection = this.data.connection;
        const updated = await updateAiConnection(() => this.#authConfig(), connection.id, {
          displayName: this._displayName.trim(),
          endpointBaseUrl: this._endpointBaseUrl.trim(),
          modelId: this._modelId.trim(),
          authenticationMode: this._authenticationMode,
          settings,
          siteScopeKey: connection.siteScopeKey,
          enabled: connection.enabled,
          expectedRevision: connection.revision,
        });

        if (this._replaceSecret && this.#needsSecret()) {
          if (!this._secret.trim()) {
            this._error = this.localize.term("contentStudio_aiConnectionSecretRequired");
            return;
          }
          if (!this.data.keyRingAllowed) {
            this._error = this.localize.term("contentStudio_aiKeyRingBlocked");
            return;
          }
          await replaceAiCredential(() => this.#authConfig(), connection.id, {
            secret: this._secret,
            expectedRevision: updated.revision,
          });
        }
      }

      this.value = { saved: true };
      this.modalContext?.submit();
    } catch (error) {
      const kind = requestErrorKind(error);
      this._error =
        kind === "forbidden"
          ? this.localize.term("contentStudio_aiConnectionsForbidden")
          : this.localize.term("contentStudio_statusFailed");
    } finally {
      this._saving = false;
    }
  }

  override render() {
    const provider = this.#provider();
    const editing = this.data?.mode === "edit";
    return html`
      <umb-body-layout headline=${editing
        ? this.localize.term("contentStudio_aiConnectionEdit")
        : this.localize.term("contentStudio_aiConnectionAdd")}>
        <div slot="header"></div>
        <div class="form">
          ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
          ${!this.data?.keyRingAllowed && this.#needsSecret()
            ? html`<p class="warn" role="status">${this.localize.term("contentStudio_aiKeyRingBlocked")}</p>`
            : nothing}

          ${editing
            ? html`<label>
                  <span>${this.localize.term("contentStudio_aiConnectionProvider")}</span>
                  <strong>${provider?.displayName ?? this._providerId}</strong>
                </label>`
            : html`<label>
                  <span>${this.localize.term("contentStudio_aiConnectionProvider")}</span>
                  <select
                    .value=${this._providerId}
                    @change=${(e: Event) => {
                      const value = (e.target as HTMLSelectElement).value;
                      this._providerId = value;
                      const next = this.data?.providers.find((p) => p.providerId === value);
                      if (next) this.#applyProviderDefaults(next);
                    }}>
                    ${this.data?.providers.map(
                      (p) => html`<option value=${p.providerId}>${p.displayName}</option>`,
                    )}
                  </select>
                </label>`}

          <label>
            <span>${this.localize.term("contentStudio_aiConnectionName")}</span>
            <uui-input
              .value=${this._displayName}
              @input=${(e: Event) => (this._displayName = (e.target as HTMLInputElement).value)}
              required></uui-input>
          </label>

          <label>
            <span>${this.localize.term("contentStudio_aiConnectionEndpoint")}</span>
            <uui-input
              .value=${this._endpointBaseUrl}
              @input=${(e: Event) => (this._endpointBaseUrl = (e.target as HTMLInputElement).value)}
              placeholder="https://api.example.com/v1"
              required></uui-input>
          </label>

          <label>
            <span>${this.localize.term("contentStudio_aiConnectionAuthMode")}</span>
            <select
              .value=${this._authenticationMode}
              @change=${(e: Event) =>
                (this._authenticationMode = (e.target as HTMLSelectElement).value)}>
              ${(provider?.authenticationModes ?? ["ApiKeyHeader"]).map(
                (mode) => html`<option value=${mode}>${mode}</option>`,
              )}
            </select>
          </label>

          <label>
            <span>${this.localize.term("contentStudio_aiConnectionModel")}</span>
            <uui-input
              .value=${this._modelId}
              @input=${(e: Event) => (this._modelId = (e.target as HTMLInputElement).value)}></uui-input>
          </label>

          ${provider?.configurationFields.map(
            (field) => html`<label>
              <span>${field.label}${field.required ? " *" : ""}</span>
              <uui-input
                .value=${this._fieldValues[field.fieldId] ?? ""}
                .placeholder=${field.placeholder ?? ""}
                @input=${(e: Event) => {
                  this._fieldValues = {
                    ...this._fieldValues,
                    [field.fieldId]: (e.target as HTMLInputElement).value,
                  };
                }}></uui-input>
              ${field.helpText ? html`<span class="meta">${field.helpText}</span>` : nothing}
            </label>`,
          )}

          ${this.#needsSecret()
            ? html`
                ${editing
                  ? html`<label class="check">
                      <uui-checkbox
                        .checked=${this._replaceSecret}
                        @change=${(e: Event) =>
                          (this._replaceSecret = (e.target as HTMLInputElement).checked)}>
                        ${this.localize.term("contentStudio_aiConnectionReplaceSecret")}
                      </uui-checkbox>
                    </label>`
                  : nothing}
                ${!editing || this._replaceSecret
                  ? html`<label>
                      <span>${this.localize.term("contentStudio_aiConnectionSecret")}</span>
                      <uui-input
                        type="password"
                        autocomplete="new-password"
                        .value=${this._secret}
                        @input=${(e: Event) => (this._secret = (e.target as HTMLInputElement).value)}
                        placeholder=${this.localize.term("contentStudio_aiConnectionSecretPlaceholder")}></uui-input>
                      <span class="meta">${this.localize.term("contentStudio_aiConnectionSecretHelp")}</span>
                    </label>`
                  : nothing}
              `
            : nothing}
        </div>

        <div slot="actions">
          <uui-button look="secondary" @click=${() => this.modalContext?.reject()}
            >${this.localize.term("contentStudio_aiConnectionCancel")}</uui-button
          >
          <uui-button look="primary" color="positive" .state=${this._saving ? "waiting" : undefined} @click=${() => void this.#save()}
            >${this.localize.term("contentStudio_aiConnectionSave")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .form {
      display: grid;
      gap: var(--uui-size-space-4);
      padding: var(--uui-size-space-5);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    .check {
      display: block;
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-font-size-small);
    }
    .error,
    .warn {
      color: var(--uui-color-danger);
    }
  `;
}

export default ContentStudioAiConnectionFormModalElement;
