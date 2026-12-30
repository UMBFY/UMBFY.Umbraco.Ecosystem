import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { fetchInqivoStatus, statusErrorKind, StatusError, type InqivoStatus, type StatusErrorKind } from "../api/inqivo-status.js";

@customElement("umbfy-inqivo-overview")
export class InqivoOverviewElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _status?: InqivoStatus;
  @state() private _error?: StatusErrorKind;
  #request?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#refresh();
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    this.#request = undefined;
    super.disconnectedCallback();
  }

  async #refresh(): Promise<void> {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._status = undefined;
    this._error = undefined;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      request.signal.throwIfAborted();
      if (!auth) throw new StatusError("unauthorized");
      const config = auth.getOpenApiConfiguration();
      const result = await fetchInqivoStatus(config, request.signal);
      if (this.#request === request && !request.signal.aborted) this._status = result;
    } catch (error) {
      if (this.#request === request && !request.signal.aborted) this._error = statusErrorKind(error);
    } finally {
      if (this.#request === request && !request.signal.aborted) this._loading = false;
    }
  }

  #renderStatus() {
    if (this._loading) return html`<p role="status"><uui-loader></uui-loader> Loading package status…</p>`;
    if (this._error) {
      const message = this._error === "forbidden"
        ? "Your user group does not have access to Inqivo. Ask an administrator to grant the Inqivo section."
        : this._error === "unauthorized"
          ? "Your session is unavailable. Sign in again, then retry."
          : "Unable to load package status. Please retry.";
      return html`<p role="alert">${message}</p>`;
    }
    if (!this._status) return html`<p role="status">Package status is unavailable.</p>`;
    return html`
      <dl data-testid="inqivo-status">
        <dt>Package</dt><dd>${this._status.name}</dd>
        <dt>Installed version</dt><dd>${this._status.version}</dd>
        <dt>Availability</dt><dd>Foundation preview</dd>
      </dl>
      <p>Design, save and publish form definitions in Forms. Open a form’s Records or Workflows tab to review accepted enquiries or configure workflows, subject to your permissions. Use Leads to manage authorized contacts and opportunities. Automatic delivery and retention remain disabled.</p>
    `;
  }

  override render() {
    return html`
      <main aria-label="Inqivo overview" data-testid="inqivo-overview">
        <header>
          <div><h1>Inqivo</h1><p>Forms, submissions and lead management</p></div>
          <uui-button label="Refresh package status" look="secondary" ?disabled=${this._loading}
            @click=${() => void this.#refresh()}>Refresh</uui-button>
        </header>
        <uui-box headline="Package status" aria-busy=${this._loading}>
          ${this.#renderStatus()}
        </uui-box>
      </main>
    `;
  }

  static override styles = [UmbTextStyles, css`
    :host { display: block; width: 100%; min-width: 0; flex: 1 1 auto; color: var(--uui-color-text); }
    main { width: 100%; box-sizing: border-box; padding: var(--uui-size-layout-1); }
    header { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap;
      gap: var(--uui-size-space-4); margin-bottom: var(--uui-size-space-6); }
    h1, header p { margin: 0; }
    header p { color: var(--uui-color-text-alt); margin-top: var(--uui-size-space-2); }
    dl { display: grid; grid-template-columns: minmax(110px, 180px) minmax(0, 1fr);
      gap: var(--uui-size-space-3) var(--uui-size-space-5); margin: 0; }
    dt { font-weight: 600; }
    dd { margin: 0; overflow-wrap: anywhere; }
    uui-loader { vertical-align: middle; margin-right: var(--uui-size-space-2); }
    @media (max-width: 480px) { dl { grid-template-columns: 1fr; } }
  `];
}

declare global {
  interface HTMLElementTagNameMap { "umbfy-inqivo-overview": InqivoOverviewElement; }
}

export default InqivoOverviewElement;
export { InqivoOverviewElement as element };
