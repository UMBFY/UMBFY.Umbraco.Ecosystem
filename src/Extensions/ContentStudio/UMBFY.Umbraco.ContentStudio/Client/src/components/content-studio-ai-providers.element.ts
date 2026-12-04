import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchAiProviders,
  type ContentStudioAiProvidersResponse,
} from "../api/content-studio-ai-providers.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

/**
 * Read-only Settings dashboard: lists installed AI provider packages.
 * Connection/credential UI is intentionally absent (M3.2.2).
 */
@customElement("umbfy-content-studio-ai-providers")
export class ContentStudioAiProvidersElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _data?: ContentStudioAiProvidersResponse;

  override connectedCallback() {
    super.connectedCallback();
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

  async #load() {
    this._loading = true;
    this._error = undefined;
    try {
      this._data = await fetchAiProviders(() => this.#authConfig());
    } catch (e) {
      this._error = requestErrorKind(e);
      this._data = undefined;
    } finally {
      this._loading = false;
    }
  }

  override render() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiProvidersTitle")}>
        <p class="meta">${this.localize.term("contentStudio_aiProvidersIntro")}</p>
        ${this._loading
          ? html`<p role="status">${this.localize.term("contentStudio_statusLoading")}</p>`
          : nothing}
        ${this._error
          ? html`<p class="error" role="alert">${this.localize.term(ERROR_TERMS[this._error])}</p>
              <uui-button look="secondary" @click=${() => void this.#load()}
                >${this.localize.term("contentStudio_statusRetry")}</uui-button
              >`
          : nothing}
        ${!this._loading && !this._error && this._data ? this.#renderBody(this._data) : nothing}
      </uui-box>
    `;
  }

  #renderBody(data: ContentStudioAiProvidersResponse) {
    if (data.providers.length === 0) {
      return html`<div class="empty" role="status">
        <p>${this.localize.term("contentStudio_aiProvidersEmpty")}</p>
        <p class="meta">${data.installHint ?? this.localize.term("contentStudio_aiProvidersInstallHint")}</p>
      </div>`;
    }

    return html`
      <ul class="list">
        ${data.providers.map(
          (p) => html`<li>
            <strong>${p.displayName}</strong>
            <span class="meta">${p.providerId} · contract ${p.contractVersion}</span>
            <p>${p.description}</p>
            <p class="meta">
              ${p.capabilities.textGeneration ? "Text · " : ""}${p.capabilities.structuredOutput ? "Structured · " : ""}
              ${p.capabilities.connectionTesting ? "Testable" : "No connection test"}
            </p>
          </li>`,
        )}
      </ul>
      ${data.rejected.length
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_aiProvidersRejected", String(data.rejected.length))}
          </p>`
        : nothing}
      <p class="meta">${this.localize.term("contentStudio_aiProvidersNoCredentials")}</p>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-font-size-small);
    }
    .empty {
      padding: var(--uui-size-space-5) 0;
    }
    .list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    .list li {
      border-top: 1px solid var(--uui-color-divider);
      padding-top: var(--uui-size-space-3);
    }
    .error,
    .warn {
      color: var(--uui-color-danger);
    }
  `;
}

export default ContentStudioAiProvidersElement;
export { ContentStudioAiProvidersElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-providers": ContentStudioAiProvidersElement;
  }
}
