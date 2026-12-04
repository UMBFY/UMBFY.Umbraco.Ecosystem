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
          <p class="intro">${this.localize.term("contentStudio_applyConfirmIntro")}</p>
          <uui-box>
            <dl class="facts">
              <div class="fact">
                <dt>${this.localize.term("contentStudio_applyAcceptedCount")}</dt>
                <dd>
                  <uui-tag look="secondary" color="positive">${data.acceptedCount}</uui-tag>
                </dd>
              </div>
              <div class="fact">
                <dt>${this.localize.term("contentStudio_applyDocument")}</dt>
                <dd><code>${data.contentKey}</code></dd>
              </div>
              <div class="fact">
                <dt>${this.localize.term("contentStudio_applyCulture")}</dt>
                <dd>${data.culture || this.localize.term("contentStudio_aiPreflightInvariant")}</dd>
              </div>
            </dl>
          </uui-box>
          <uui-box>
            <p class="notice" role="note">${this.localize.term("contentStudio_applyDraftOnlyWarning")}</p>
          </uui-box>
          ${data.workspaceDirty
            ? html`<p class="warn" role="alert">${this.localize.term("contentStudio_applyWorkspaceDirty")}</p>`
            : nothing}
          ${data.blockingReason ? html`<p class="warn" role="alert">${data.blockingReason}</p>` : nothing}
          ${data.conflicts.length
            ? html`<uui-box>
                <ul class="conflicts" role="alert">
                  ${data.conflicts.map((c) => html`<li>${c.message}</li>`)}
                </ul>
              </uui-box>`
            : nothing}
        </div>
        <div slot="actions">
          <uui-button
            look="secondary"
            label=${this.localize.term("contentStudio_inventoryClose")}
            @click=${() => this.#cancel()}
            >${this.localize.term("contentStudio_inventoryClose")}</uui-button
          >
          <uui-button
            look="primary"
            color="positive"
            label=${this.localize.term("contentStudio_applyConfirmAction")}
            ?disabled=${blocked}
            @click=${() => this.#confirm()}
            >${this.localize.term("contentStudio_applyConfirmAction")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = [
    css`
      .body {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        padding: 0 var(--uui-size-layout-1) var(--uui-size-layout-1);
      }

      .intro {
        margin: 0;
      }

      .facts {
        margin: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }

      .fact {
        display: grid;
        grid-template-columns: minmax(8rem, 12rem) 1fr;
        gap: var(--uui-size-space-3);
        align-items: center;
      }

      .fact dt {
        margin: 0;
        font-weight: 600;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .fact dd {
        margin: 0;
      }

      .notice {
        margin: 0;
        color: var(--uui-color-text-alt);
      }

      .warn {
        margin: 0;
        color: var(--uui-color-warning-standalone);
      }

      .conflicts {
        margin: 0;
        padding-left: var(--uui-size-space-5);
        color: var(--uui-color-danger-standalone);
      }

      @media (max-width: 520px) {
        .fact {
          grid-template-columns: 1fr;
          gap: var(--uui-size-space-1);
        }
      }
    `,
  ];
}

export default ContentStudioApplyConfirmModalElement;
export { ContentStudioApplyConfirmModalElement as element };
