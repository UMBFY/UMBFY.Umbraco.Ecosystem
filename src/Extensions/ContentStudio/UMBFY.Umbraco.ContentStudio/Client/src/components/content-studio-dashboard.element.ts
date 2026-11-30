import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchContentStudioStatus,
  statusErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioStatus,
  type ContentStudioStatusErrorKind,
} from "../api/content-studio-status.api.js";

const ERROR_TERMS: Record<ContentStudioStatusErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

@customElement("umbfy-content-studio-dashboard")
export class ContentStudioDashboardElement extends UmbLitElement {
  @state()
  private _status?: ContentStudioStatus;

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioStatusErrorKind;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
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
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;
    this._loading = true;
    this._error = undefined;

    try {
      this._status = await fetchContentStudioStatus(() => this.#authConfig(), abort.signal);
    } catch (error) {
      if (abort.signal.aborted) return;
      this._status = undefined;
      this._error = statusErrorKind(error);
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  override render() {
    return html`
      <header class="header">
        <h1>${this.localize.term("contentStudio_title")}</h1>
        <p class="tagline">${this.localize.term("contentStudio_tagline")}</p>
      </header>
      <uui-box headline=${this.localize.term("contentStudio_statusHeadline")}>${this.#renderStatus()}</uui-box>
      ${this._status ? this.#renderEmptyState() : nothing}
    `;
  }

  #renderStatus() {
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_statusLoading")}</span>
      </div>`;
    }

    if (this._error) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
        ${this._error === "failed"
          ? html`<uui-button look="secondary" @click=${() => void this.#load()}>
              ${this.localize.term("contentStudio_statusRetry")}
            </uui-button>`
          : nothing}
      </div>`;
    }

    if (!this._status) return nothing;

    return html`<div class="status">
      <uui-tag color="positive" look="primary">${this.localize.term("contentStudio_statusInstalled")}</uui-tag>
      <span>${this.localize.term("contentStudio_statusVersion", this._status.version)}</span>
    </div>`;
  }

  #renderEmptyState() {
    return html`<section class="empty" aria-labelledby="content-studio-empty-title">
      <umb-icon name="icon-search" aria-hidden="true"></umb-icon>
      <h2 id="content-studio-empty-title">${this.localize.term("contentStudio_emptyTitle")}</h2>
      <p>${this.localize.term("contentStudio_emptyBody")}</p>
    </section>`;
  }

  static override styles = [
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-layout-1);
        padding: var(--uui-size-layout-1);
        max-width: 960px;
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .tagline {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
      }

      .status {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
      }

      .empty {
        display: flex;
        flex-direction: column;
        align-items: center;
        text-align: center;
        padding: var(--uui-size-layout-2) var(--uui-size-layout-1);
        border: 1px dashed var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        color: var(--uui-color-text-alt);
      }

      .empty umb-icon {
        font-size: var(--uui-size-12);
      }

      .empty h2 {
        margin: var(--uui-size-space-4) 0 var(--uui-size-space-2);
        font-size: var(--uui-type-h5-size);
        color: var(--uui-color-text);
      }

      .empty p {
        margin: 0;
        max-width: 60ch;
      }
    `,
  ];
}

export default ContentStudioDashboardElement;
export { ContentStudioDashboardElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-dashboard": ContentStudioDashboardElement;
  }
}
