import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type {
  BusinessProfileCreateModalData,
  BusinessProfileCreateModalValue,
} from "./business-profile-create.modal.token.js";

@customElement("umbfy-content-studio-business-profile-create-modal")
export class ContentStudioBusinessProfileCreateModalElement extends UmbModalBaseElement<
  BusinessProfileCreateModalData,
  BusinessProfileCreateModalValue
> {
  @state() private _displayName = "";
  @state() private _error?: string;

  override connectedCallback(): void {
    super.connectedCallback();
    this._displayName = this.data?.displayName?.trim() ?? "";
  }

  #submit(): void {
    const displayName = this._displayName.trim();
    if (!displayName) {
      this._error = this.localize.term("contentStudio_biDisplayNameRequired");
      return;
    }
    this.value = { displayName };
    this.modalContext?.submit();
  }

  override render() {
    return html`
      <umb-body-layout headline=${this.localize.term("contentStudio_biCreate")}>
        <div class="form">
          ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
          <p class="meta">${this.localize.term("contentStudio_bpCreateIntro")}</p>
          <label>
            <strong>${this.localize.term("contentStudio_bpCreateName")}</strong>
            <span class="meta">${this.localize.term("contentStudio_bpCreateNameHelp")}</span>
            <uui-input
              label=${this.localize.term("contentStudio_bpCreateName")}
              data-testid="cs-profile-name"
              maxlength="200"
              .value=${this._displayName}
              @input=${(e: Event) => {
                this._displayName = (e.target as HTMLInputElement).value;
                this._error = undefined;
              }}
              @keydown=${(e: KeyboardEvent) => {
                if (e.key === "Enter") this.#submit();
              }}
              required
              autofocus
            ></uui-input>
          </label>
        </div>
        <div slot="actions">
          <uui-button look="secondary" label=${this.localize.term("contentStudio_bpCancel")} @click=${() => this.modalContext?.reject()}></uui-button>
          <uui-button
            look="primary"
            color="positive"
            data-testid="cs-profile-create-confirm"
            label=${this.localize.term("contentStudio_bpCreateButton")}
            @click=${() => this.#submit()}
          ></uui-button>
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
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      margin: 0;
    }
    .error {
      color: var(--uui-color-danger);
      margin: 0;
    }
  `;
}

export default ContentStudioBusinessProfileCreateModalElement;
