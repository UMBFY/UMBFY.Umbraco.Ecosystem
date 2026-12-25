import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  discoverAiModels,
  updateAiConnection,
  type AiModelOption,
} from "../api/content-studio-ai-connections.api.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  requestErrorKind,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import { sanitizeProviderMessage } from "../components/studio/ai-connection-wizard.js";
import { IMAGE_MODEL_FIELD } from "../components/studio/model-picker.helpers.js";
import "../components/studio/content-studio-model-picker.element.js";
import type { AiModelsModalData, AiModelsModalValue } from "./ai-models.modal.token.js";

/** Changes only the models that people can use with a connection. Its key, address and consent stay as they are. */
@customElement("umbfy-content-studio-ai-models-modal")
export class ContentStudioAiModelsModalElement extends UmbModalBaseElement<AiModelsModalData, AiModelsModalValue> {
  @state() private _loading = true;
  @state() private _saving = false;
  @state() private _error?: string;
  @state() private _listError?: string;
  @state() private _models: AiModelOption[] = [];
  @state() private _text: string[] = [];
  @state() private _pictures: string[] = [];

  override connectedCallback(): void {
    super.connectedCallback();
    this._text = this.data?.connection.allowedModels ?? [];
    this._pictures = this.data?.connection.allowedPictureModels ?? [];
    void this.#load();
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

  async #load(): Promise<void> {
    if (!this.data?.canListModels) {
      this._loading = false;
      return;
    }
    this._loading = true;
    this._listError = undefined;
    try {
      const result = await discoverAiModels(() => this.#authConfig(), this.data.connection.id);
      this._models = result.models;
      if (result.errorKind) this._listError = sanitizeProviderMessage(result.message ?? undefined) || result.errorKind;
    } catch {
      this._listError = this.localize.term("contentStudio_statusFailed");
    } finally {
      this._loading = false;
    }
  }

  async #save(): Promise<void> {
    const connection = this.data?.connection;
    if (!connection || this._saving) return;
    if (!this._text.length) {
      this._error = this.localize.term("contentStudio_aiWizardModelRequired");
      return;
    }
    this._saving = true;
    this._error = undefined;
    try {
      const settings = { ...connection.settings };
      if (this._pictures.length) settings[IMAGE_MODEL_FIELD] = this._pictures[0];
      else delete settings[IMAGE_MODEL_FIELD];
      await updateAiConnection(() => this.#authConfig(), connection.id, {
        displayName: connection.displayName,
        endpointBaseUrl: connection.endpointBaseUrl,
        modelId: this._text[0],
        allowedModels: this._text,
        allowedPictureModels: this._pictures,
        authenticationMode: connection.authenticationMode,
        settings,
        siteScopeKey: connection.siteScopeKey,
        enabled: connection.enabled,
        expectedRevision: connection.revision,
      });
      this.value = { saved: true };
      this.modalContext?.submit();
    } catch (error) {
      this._error =
        requestErrorKind(error) === "forbidden"
          ? this.localize.term("contentStudio_aiConnectionsForbidden")
          : error instanceof ContentStudioRequestError
            ? formatContentStudioValidationError(error)
            : this.localize.term("contentStudio_statusFailed");
    } finally {
      this._saving = false;
    }
  }

  override render() {
    return html`
      <umb-body-layout headline=${this.localize.term("contentStudio_modelsTitle", this.data?.connection.displayName ?? "")}>
        <div class="body">
          ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : this.#renderPickers()}
        </div>
        <div slot="actions">
          <uui-button look="secondary" @click=${() => this.modalContext?.reject()}
            >${this.localize.term("contentStudio_aiConnectionCancel")}</uui-button
          >
          <uui-button
            look="primary"
            color="positive"
            data-testid="cs-ai-models-save"
            .state=${this._saving ? "waiting" : undefined}
            ?disabled=${this._loading}
            @click=${() => void this.#save()}
            >${this.localize.term("contentStudio_modelsSave")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  #renderPickers() {
    return html`
      ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
      ${this._listError
        ? html`<p role="alert" data-testid="cs-ai-models-list-error">
            ${this.localize.term("contentStudio_modelsListFailed")} ${this._listError}
          </p>`
        : nothing}
      <p>${this.localize.term("contentStudio_modelsIntro")}</p>
      <uui-box>
        <umbfy-content-studio-model-picker
          multiple
          data-testid="cs-ai-models-text"
          .label=${this.localize.term("contentStudio_modelsForText")}
          .models=${this._models}
          .values=${this._text}
          ?disabled=${this._saving}
          @umbfy-models-change=${(e: CustomEvent<string[]>) => (this._text = e.detail)}></umbfy-content-studio-model-picker>
      </uui-box>
      ${this.data?.canMakePictures
        ? html`<uui-box>
            <umbfy-content-studio-model-picker
              multiple
              purpose="image"
              data-testid="cs-ai-models-image"
              .label=${this.localize.term("contentStudio_modelsForPictures")}
              .models=${this._models}
              .values=${this._pictures}
              ?disabled=${this._saving}
              @umbfy-models-change=${(e: CustomEvent<string[]>) =>
                (this._pictures = e.detail)}></umbfy-content-studio-model-picker>
          </uui-box>`
        : nothing}
    `;
  }

  static override styles = css`
    .body {
      display: grid;
      gap: var(--uui-size-space-5);
    }
    p {
      margin: 0;
    }
    .error {
      color: var(--uui-color-danger-standalone, var(--uui-color-danger));
    }
  `;
}

export default ContentStudioAiModelsModalElement;
