import { css, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchStarterSites } from "../api/starter-sites.api.js";

/** A Starter Kit page in the UMBFY section: title, one line of help, and content that needs the API. */
export abstract class UmbfyStarterKitPageElement extends UmbLitElement {
  protected abstract readonly headline: string;
  protected abstract readonly description: string;

  @state() protected _getConfig?: StarterKitAuthConfigProvider;
  @state() protected _isAdmin = false;
  @state() private _loadError = false;

  override async connectedCallback(): Promise<void> {
    super.connectedCallback();
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("No auth context");
      const getConfig: StarterKitAuthConfigProvider = async () => auth.getOpenApiConfiguration();
      this._isAdmin = (await fetchStarterSites(getConfig)).canCreate;
      this._getConfig = getConfig;
    } catch {
      this._loadError = true;
    }
  }

  /** Rendered once the API can be called and the user's rights are known. */
  protected abstract renderPage(): unknown;

  override render() {
    return html`
      <header>
        <h1>${this.headline}</h1>
        <p>${this.description}</p>
      </header>
      ${this._loadError
        ? html`<uui-box><p class="error">This page could not be loaded. Reload it and try again.</p></uui-box>`
        : this._getConfig
          ? this.renderPage()
          : html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`}
    `;
  }

  static override styles = [
    css`
      :host { display: grid; gap: var(--uui-size-space-5); box-sizing: border-box; max-width: 80rem; margin-inline: auto; padding: var(--uui-size-space-6); }
      h1 { margin: 0; font-size: var(--uui-type-h3-size); line-height: 1.3; }
      header p { margin: var(--uui-size-space-1) 0 0; max-width: 48rem; color: var(--uui-color-text-alt); }
      .muted { color: var(--uui-color-text-alt); }
      .error { color: var(--uui-color-danger); }
    `,
  ];
}
