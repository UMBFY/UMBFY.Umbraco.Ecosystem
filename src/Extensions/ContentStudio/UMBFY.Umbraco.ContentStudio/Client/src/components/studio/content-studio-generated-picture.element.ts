import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { GeneratedPicture } from "../../api/content-studio-page-content.api.js";

/**
 * Shows one picture that waits for approval. The picture has no public address, so it is loaded with the user's sign-in
 * and shown from memory.
 */
@customElement("umbfy-content-studio-generated-picture")
export class ContentStudioGeneratedPictureElement extends UmbLitElement {
  @property({ attribute: false })
  picture?: GeneratedPicture;

  @property({ attribute: false })
  load?: (id: string, signal: AbortSignal) => Promise<Blob>;

  @property({ type: Boolean })
  disabled = false;

  @state()
  private _url?: string;

  @state()
  private _failed = false;

  #loading?: AbortController;

  #shown?: string;

  protected override updated(changed: PropertyValues<this>) {
    if ((changed.has("picture") || changed.has("load")) && this.picture?.id !== this.#shown) void this.#show();
  }

  override connectedCallback() {
    super.connectedCallback();
    if (this.hasUpdated) void this.#show();
  }

  override disconnectedCallback() {
    this.#clear();
    super.disconnectedCallback();
  }

  #clear() {
    this.#loading?.abort();
    if (this._url) URL.revokeObjectURL(this._url);
    this._url = undefined;
    this._failed = false;
    this.#shown = undefined;
  }

  async #show() {
    this.#clear();
    const id = this.picture?.id;
    if (!id || !this.load) return;
    this.#shown = id;
    const loading = (this.#loading = new AbortController());
    try {
      const blob = await this.load(id, loading.signal);
      if (!loading.signal.aborted) this._url = URL.createObjectURL(blob);
    } catch {
      if (!loading.signal.aborted) this._failed = true;
    }
  }

  override render() {
    const picture = this.picture;
    if (!picture) return nothing;
    return html`<figure data-testid=${`cs-generated-picture-${picture.id}`}>
      ${this._url
        ? html`<img src=${this._url} alt=${picture.description} />`
        : this._failed
          ? html`<p>${this.localize.term("contentStudio_generatedPictureLoadFailed")}</p>`
          : html`<uui-loader></uui-loader>`}
      <figcaption>${picture.description}</figcaption>
      ${picture.canApprove
        ? html`<uui-button
            look="primary"
            ?disabled=${this.disabled || !this._url}
            label=${this.localize.term("contentStudio_generatedPictureApprove")}
            @click=${() => this.dispatchEvent(new CustomEvent("umbfy-picture-approve"))}
          ></uui-button>`
        : html`<p>${this.localize.term("contentStudio_generatedPictureOtherPerson")}</p>`}
    </figure>`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      figure {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        display: grid;
        gap: var(--uui-size-space-3);
        justify-items: start;
        margin: var(--uui-size-space-4) 0 0;
        padding: var(--uui-size-space-3);
      }
      img {
        height: auto;
        max-height: 320px;
        max-width: 100%;
      }
      p {
        margin: 0;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-generated-picture": ContentStudioGeneratedPictureElement;
  }
}
