import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbFocus } from "@umbraco-cms/backoffice/lit-element";
import type {
  SafeDeleteBulkDto,
  SafeDeleteDecision,
  SafeDeleteTargetDto,
} from "../api/safe-delete.api.js";
import { confirmSafeDelete, evaluateSafeDelete } from "../api/safe-delete.api.js";
import { contentGuardRealtimeClient } from "../services/content-guard-realtime.client.js";
import type {
  SafeDeleteConfirmModalData,
  SafeDeleteConfirmModalValue,
} from "./safe-delete-confirm-modal.token.js";
import { resolveEditorDisplayName } from "../ui/display-name.js";
import { resolveReferenceLabel } from "../ui/path-display.js";
import "../ui/umbfy-package-header.element.js";

@customElement("umbfy-content-guard-safe-delete-confirm-modal")
export class ContentGuardSafeDeleteConfirmModalElement extends UmbModalBaseElement<
  SafeDeleteConfirmModalData,
  SafeDeleteConfirmModalValue
> {
  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _evaluation?: SafeDeleteTargetDto;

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

      const bulk: SafeDeleteBulkDto = await evaluateSafeDelete(
        async () => auth.getOpenApiConfiguration(),
        [{ targetKey: this.data.unique, targetKind: this.data.targetKind }],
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
        const result = await confirmSafeDelete(async () => auth.getOpenApiConfiguration(), {
          targetKey: this.data.unique,
          targetKind: this.data.targetKind,
          fingerprint: this._evaluation.fingerprint,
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

  #decisionLabel(decision: SafeDeleteDecision): string {
    switch (decision) {
      case "safe":
        return this.localize.term("contentGuard_safeDelete_decisionSafe");
      case "warning":
        return this.localize.term("contentGuard_safeDelete_decisionWarning");
      case "requiresConfirmation":
        return this.localize.term("contentGuard_safeDelete_decisionConfirm");
      case "blocked":
        return this.localize.term("contentGuard_safeDelete_decisionBlocked");
      case "indeterminate":
        return this.localize.term("contentGuard_safeDelete_decisionIndeterminate");
      default:
        return decision;
    }
  }

  override render() {
    const name = resolveEditorDisplayName(
      [this._evaluation?.targetDisplayName, this.data?.itemName],
      this.localize.term("contentGuard_displayName_thisItem"),
    );
    const decision = this._evaluation?.decision;

    return html`
      <uui-dialog-layout class="uui-text" headline="">
        <div slot="headline" class="modal-headline">
          <umbfy-package-header
            mode="compact"
            .title=${this.localize.term("contentGuard_safeDelete_title")}
          ></umbfy-package-header>
        </div>
        ${this._loading
          ? html`<p>${this.localize.term("contentGuard_safeDelete_loading")}</p>`
          : nothing}
        ${this._stale
          ? html`<p class="warn">Dependency state changed — evaluation refreshed.</p>`
          : nothing}
        ${this._error
          ? html`<p class="error">${this.localize.term("contentGuard_safeDelete_error")}</p>`
          : nothing}
        ${this._evaluation
          ? html`
              <p>
                ${this.localize.term("contentGuard_safeDelete_summary", name)}
              </p>
              <p class="decision decision--${decision}">
                ${this.#decisionLabel(this._evaluation.decision)}
              </p>
              <p>
                ${this.localize.term(
                  "contentGuard_safeDelete_visibleCount",
                  String(this._evaluation.visibleDependencyTotal),
                )}
              </p>
              ${this._evaluation.hasRestrictedDependencies
                ? html`<p class="restricted">
                    ${this.localize.term("contentGuard_safeDelete_restricted")}
                  </p>`
                : nothing}
              ${this._evaluation.visibleItems.length
                ? html`
                    <ul class="deps">
                      ${this._evaluation.visibleItems.map((item) => {
                        const reference = resolveReferenceLabel(item.dependencyPathDisplay);
                        return html`
                          <li>
                            <strong>${item.sourceName || "—"}</strong>
                            <span>${item.propertyName || item.propertyAlias}</span>
                            ${item.culture
                              ? html`<span>${item.culture}</span>`
                              : nothing}
                            ${reference
                              ? html`<span class="path">${reference}</span>`
                              : nothing}
                          </li>
                        `;
                      })}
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
          color="danger"
          look="primary"
          ?disabled=${this._loading || this._error || !this.#canProceed || this._confirming}
          label=${this.localize.term("contentGuard_safeDelete_confirm")}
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

    .deps {
      margin: 0;
      padding-left: 1.2rem;
      max-height: 240px;
      overflow: auto;
    }

    .deps li {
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

export default ContentGuardSafeDeleteConfirmModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-safe-delete-confirm-modal": ContentGuardSafeDeleteConfirmModalElement;
  }
}
