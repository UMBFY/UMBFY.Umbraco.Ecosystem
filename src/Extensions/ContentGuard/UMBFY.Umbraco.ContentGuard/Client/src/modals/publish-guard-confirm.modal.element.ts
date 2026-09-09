import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbFocus } from "@umbraco-cms/backoffice/lit-element";
import type {
  PublishGuardBulkDto,
  PublishGuardDecision,
  PublishGuardTargetDto,
} from "../api/publish-guard.api.js";
import { confirmPublishGuard, evaluatePublishGuard } from "../api/publish-guard.api.js";
import { contentGuardRealtimeClient } from "../services/content-guard-realtime.client.js";
import type {
  PublishGuardConfirmModalData,
  PublishGuardConfirmModalValue,
} from "./publish-guard-confirm-modal.token.js";
import { resolveEditorDisplayName } from "../ui/display-name.js";
import { resolveReferenceLabel } from "../ui/path-display.js";
import "../ui/umbfy-package-header.element.js";

@customElement("umbfy-content-guard-publish-guard-confirm-modal")
export class ContentGuardPublishGuardConfirmModalElement extends UmbModalBaseElement<
  PublishGuardConfirmModalData,
  PublishGuardConfirmModalValue
> {
  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _evaluation?: PublishGuardTargetDto;

  @state()
  private _confirming = false;

  @state()
  private _stale = false;

  #unsubInvalidation?: () => void;

  override firstUpdated(): void {
    this.#unsubInvalidation = contentGuardRealtimeClient.onInvalidationDebounced(() => {
      this._stale = true;
      void this.#load({ background: true });
    });
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#unsubInvalidation?.();
    this.#unsubInvalidation = undefined;
    super.disconnectedCallback();
  }

  async #load(options?: { background?: boolean }): Promise<void> {
    if (!this.data) {
      this._error = true;
      this._loading = false;
      return;
    }

    if (!options?.background) {
      this._loading = true;
    }
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const bulk: PublishGuardBulkDto = await evaluatePublishGuard(
        async () => auth.getOpenApiConfiguration(),
        [{ sourceKey: this.data.unique, cultures: this.data.cultures ?? null }],
      );
      this._evaluation = bulk.targets[0];
      this._error = !this._evaluation;
      if (options?.background) {
        this._stale = false;
      }
    } catch {
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  get #canProceed(): boolean {
    const decision = this._evaluation?.decision;
    if (!decision) {
      return false;
    }
    return decision === "safe" || decision === "warning" || decision === "requiresConfirmation";
  }

  #findingExplanation(code: string): string {
    switch (code) {
      case "TargetCultureMissing":
        return this.localize.term("contentGuard_publishGuard_codeTargetCultureMissing");
      case "TargetCultureUnpublished":
        return this.localize.term("contentGuard_publishGuard_codeTargetCultureUnpublished");
      case "CultureFallbackUnavailable":
        return this.localize.term("contentGuard_publishGuard_codeCultureFallbackUnavailable");
      default:
        return code;
    }
  }

  async #onConfirm(): Promise<void> {
    if (!this.data || !this._evaluation || !this.#canProceed) {
      return;
    }

    this._confirming = true;
    try {
      if (this._evaluation.decision === "requiresConfirmation") {
        const auth = await this.getContext(UMB_AUTH_CONTEXT);
        if (!auth) {
          throw new Error("Missing auth context");
        }
        const result = await confirmPublishGuard(async () => auth.getOpenApiConfiguration(), {
          sourceKey: this.data.unique,
          fingerprint: this._evaluation.fingerprint,
          context: this._evaluation.context,
          cultures: this.data.cultures ?? null,
        });
        if (!result.confirmed) {
          this._error = true;
          return;
        }
      }

      this.value = { confirmed: true };
      this._submitModal();
    } catch {
      this._error = true;
    } finally {
      this._confirming = false;
    }
  }

  #decisionLabel(decision: PublishGuardDecision): string {
    switch (decision) {
      case "safe":
        return this.localize.term("contentGuard_publishGuard_decisionSafe");
      case "warning":
        return this.localize.term("contentGuard_publishGuard_decisionWarning");
      case "requiresConfirmation":
        return this.localize.term("contentGuard_publishGuard_decisionConfirm");
      case "blocked":
        return this.localize.term("contentGuard_publishGuard_decisionBlocked");
      case "indeterminate":
        return this.localize.term("contentGuard_publishGuard_decisionIndeterminate");
      default:
        return decision;
    }
  }

  override render() {
    const name = resolveEditorDisplayName(
      [this.data?.itemName],
      this.localize.term("contentGuard_displayName_thisItem"),
    );
    const decision = this._evaluation?.decision;

    return html`
      <uui-dialog-layout
        class="uui-text"
        headline="">
        <div slot="headline" class="modal-headline">
          <umbfy-package-header
            mode="compact"
            .title=${this.localize.term("contentGuard_publishGuard_title")}
          ></umbfy-package-header>
        </div>
        ${this._loading
          ? html`<p>${this.localize.term("contentGuard_publishGuard_loading")}</p>`
          : nothing}
        ${this._stale
          ? html`<p class="warn">Dependency state changed — evaluation refreshed.</p>`
          : nothing}
        ${this._error
          ? html`<p class="error">${this.localize.term("contentGuard_publishGuard_error")}</p>`
          : nothing}
        ${this._evaluation
          ? html`
              <p>
                ${this.localize.term("contentGuard_publishGuard_summary", name)}
              </p>
              <p class="decision decision--${decision}">
                ${this.#decisionLabel(this._evaluation.decision)}
              </p>
              <p>
                ${this.localize.term(
                  "contentGuard_publishGuard_visibleCount",
                  String(this._evaluation.visibleFindingTotal),
                )}
              </p>
              ${this._evaluation.hasRestrictedFindings
                ? html`<p class="restricted">
                    ${this.localize.term("contentGuard_publishGuard_restricted")}
                  </p>`
                : nothing}
              ${this._evaluation.visibleFindings.length
                ? html`
                    <ul class="findings">
                      ${this._evaluation.visibleFindings.map(
                        (item) => html`
                          <li>
                            <strong>${item.targetName || item.code}</strong>
                            <span>${this.#findingExplanation(item.code)}</span>
                            <span>${item.propertyName || item.propertyAlias}</span>
                            ${item.culture
                              ? html`<span>${item.culture}</span>`
                              : nothing}
                            ${item.effectiveCulture
                              ? html`<span>${item.effectiveCulture}</span>`
                              : nothing}
                            ${item.targetState
                              ? html`<span>${item.targetState}</span>`
                              : nothing}
                            ${resolveReferenceLabel(item.dependencyPathDisplay)
                              ? html`<span class="path">${resolveReferenceLabel(item.dependencyPathDisplay)}</span>`
                              : nothing}
                          </li>
                        `,
                      )}
                    </ul>
                  `
                : nothing}
            `
          : nothing}

        <uui-button
          slot="actions"
          id="cancel"
          label=${this.localize.term("general_cancel")}
          @click=${this._rejectModal}
          ${umbFocus()}></uui-button>
        <uui-button
          slot="actions"
          id="confirm"
          color="positive"
          look="primary"
          ?disabled=${this._loading || this._error || !this.#canProceed || this._confirming}
          label=${this.localize.term("contentGuard_publishGuard_confirm")}
          @click=${this.#onConfirm}></uui-button>
      </uui-dialog-layout>
    `;
  }

  static override styles = css`
    .modal-headline {
      display: block;
    }

    .error,
    .warn,
    .restricted {
      color: var(--uui-color-danger);
    }

    .decision {
      font-weight: 600;
    }

    .decision--blocked,
    .decision--indeterminate {
      color: var(--uui-color-danger);
    }

    .decision--warning,
    .decision--requiresConfirmation {
      color: var(--uui-color-warning, #ad7a00);
    }

    .findings {
      margin: 0;
      padding-left: 1.2rem;
      max-height: 240px;
      overflow: auto;
    }

    .findings li {
      margin: 0.35rem 0;
      display: grid;
      gap: 0.15rem;
    }

    .path {
      opacity: 0.8;
      font-size: 0.9em;
    }
  `;
}

export default ContentGuardPublishGuardConfirmModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-publish-guard-confirm-modal": ContentGuardPublishGuardConfirmModalElement;
  }
}
