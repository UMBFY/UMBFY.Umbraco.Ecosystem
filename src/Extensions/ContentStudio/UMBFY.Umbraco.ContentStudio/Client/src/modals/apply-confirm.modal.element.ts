import { css, customElement, html, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { ApplyConfirmModalData, ApplyConfirmModalValue } from "./apply-confirm.modal.token.js";

@customElement("umbfy-content-studio-apply-confirm-modal")
export class ContentStudioApplyConfirmModalElement extends UmbModalBaseElement<
  ApplyConfirmModalData,
  ApplyConfirmModalValue
> {
  #confirm() {
    this.value = { confirmed: true };
    this.modalContext?.submit();
  }

  #cancel() {
    this.value = { confirmed: false };
    this.modalContext?.reject();
  }

  override render() {
    const data = this.data;
    if (!data) return nothing;
    const blocked = data.workspaceDirty || !!data.blockingReason || data.conflicts.length > 0;
    return html`
      <umb-body-layout headline=${this.localize.term("contentStudio_applyConfirmTitle")}>
        <div class="body">
          <p>${this.localize.term("contentStudio_applyConfirmIntro")}</p>
          <ul>
            <li>${this.localize.term("contentStudio_applyAcceptedCount")}: <strong>${data.acceptedCount}</strong></li>
            <li>${this.localize.term("contentStudio_applyDocument")}: <code>${data.contentKey}</code></li>
            <li>
              ${this.localize.term("contentStudio_applyCulture")}:
              ${data.culture || this.localize.term("contentStudio_aiPreflightInvariant")}
            </li>
          </ul>
          <p class="warn" role="status">${this.localize.term("contentStudio_applyDraftOnlyWarning")}</p>
          ${data.workspaceDirty
            ? html`<p class="warn" role="alert">${this.localize.term("contentStudio_applyWorkspaceDirty")}</p>`
            : nothing}
          ${data.blockingReason
            ? html`<p class="warn" role="alert">${data.blockingReason}</p>`
            : nothing}
          ${data.conflicts.length
            ? html`<ul class="conflicts" role="alert">
                ${data.conflicts.map((c) => html`<li>${c.message}</li>`)}
              </ul>`
            : nothing}
        </div>
        <div slot="actions">
          <uui-button look="secondary" @click=${() => this.#cancel()}
            >${this.localize.term("contentStudio_inventoryClose")}</uui-button
          >
          <uui-button look="primary" color="positive" ?disabled=${blocked} @click=${() => this.#confirm()}
            >${this.localize.term("contentStudio_applyConfirmAction")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = [
    css`
      .body {
        padding: 0 var(--uui-size-layout-1) var(--uui-size-layout-1);
      }
      .warn {
        color: var(--uui-color-warning-standalone);
      }
      .conflicts {
        color: var(--uui-color-danger-standalone);
      }
    `,
  ];
}

export default ContentStudioApplyConfirmModalElement;
export { ContentStudioApplyConfirmModalElement as element };
