import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbConfirmModal, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import type { ComparisonDifferenceDto } from "../api/comparisons.api.js";
import {
  approveDeployment,
  deploy,
  deployApproved,
  fetchPendingDeployments,
  previewDeploy,
  rejectDeployment,
  type DeployOutcomeDto,
  type DeployPreviewDto,
  type PendingDeploymentDto,
} from "../api/deploy.api.js";
import { listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import { ensureLocalEnvironment, fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import type { GetConfig } from "../api/request.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { UMBFY_EM_CONNECT_ENVIRONMENT_MODAL } from "../modals/connect-environment.modal.token.js";
import { UMBFY_EM_DIFFERENCE_DETAILS_MODAL } from "../modals/difference-details.modal.token.js";
import { isContent, isFor, isRoot, toContent, type DeployItem } from "../ui/deploy-item.js";
import { defaultSelection, groupByKind, isDeployable } from "../ui/deploy-selection.js";
import { kindLabel } from "../ui/kind-labels.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/empty-state.element.js";
import "../ui/status-badge.element.js";
import "../ui/transfer-progress.element.js";

const POLL_MS = 1500;

/** Pick a target, look at the changes, deploy. Everything in between is the server's work. */
@customElement("umbfy-environment-manager-deploy")
export class UmbfyEnvironmentManagerDeployElement extends UmbLitElement {
  /** Set when opened from a tree: deploys that item instead of the whole schema. */
  @property({ attribute: false }) item?: DeployItem;

  @state() private _descendants = false;
  @state() private _linkedMedia = true;
  @state() private _environments?: EnvironmentDto[];
  @state() private _source = "";
  @state() private _target = "";
  @state() private _preview?: DeployPreviewDto;
  @state() private _selected = new Set<string>();
  @state() private _busy: "" | "comparing" | "deploying" | "deciding" = "";
  @state() private _error = "";
  @state() private _outcome?: DeployOutcomeDto;
  @state() private _running?: DeploymentDto;
  @state() private _pending: PendingDeploymentDto[] = [];

  /** Raised whenever a newer comparison makes an answer on its way outdated. */
  #comparison = 0;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  #getConfig: GetConfig = async () => {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return auth.getOpenApiConfiguration();
  };

  #t(key: string, ...args: unknown[]): string {
    return this.localize.term(`environmentManager_${key}`, ...args);
  }

  #name(id: string): string {
    return this._environments?.find((e) => e.id === id)?.name ?? id;
  }

  async #load(): Promise<void> {
    try {
      let { items } = await fetchEnvironments(this.#getConfig);
      if (!items.some((e) => e.type === "Local")) {
        // Someone may come here first; without this site in the list there is nothing to deploy from.
        await ensureLocalEnvironment(this.#getConfig);
        ({ items } = await fetchEnvironments(this.#getConfig));
      }
      this._environments = items.filter((e) => e.isEnabled);
      const here = (this._environments.find((e) => e.type === "Local") ?? this._environments[0])?.id ?? "";
      const others = this._environments.filter((e) => e.id !== here);
      const only = others.length === 1 ? others[0].id : "";
      if (this.item?.direction === "pull") {
        this._target ||= here;
        this._source ||= only;
      } else {
        this._source ||= here;
        this._target ||= only;
      }
    } catch (error) {
      this._environments = [];
      this.#fail(error);
    }

    await this.#loadPending();
    if (this._source && this._target) await this.#compare();
  }

  async #loadPending(): Promise<void> {
    try {
      this._pending = await fetchPendingDeployments(this.#getConfig);
    } catch (error) {
      this.#fail(error);
    }
  }

  #fail(error: unknown): void {
    this._error = error instanceof Error ? error.message : this.#t("deployUnknownError");
  }

  #pick(source: string, target: string): void {
    this._source = source;
    this._target = target;
    this._preview = undefined;
    this._outcome = undefined;
    void this.#compare();
  }

  async #compare(): Promise<void> {
    const comparison = ++this.#comparison;
    this._preview = undefined;
    this._error = "";
    if (!this._source || !this._target || this._source === this._target) {
      this._busy = "";
      return;
    }

    this._busy = "comparing";
    try {
      const preview = await previewDeploy(this.#getConfig, {
        sourceEnvironmentId: this._source,
        targetEnvironmentId: this._target,
        content: this.item && toContent(this.item, this._descendants, this._linkedMedia),
      });
      if (comparison !== this.#comparison) return;
      if (this.item && !isContent(this.item)) {
        // A document type is part of the schema: the same comparison, showing that one. What it needs is added on deploy.
        preview.differences = preview.differences.filter((d) => isFor(d, this.item!));
      }
      this._preview = preview;
      this._selected = defaultSelection(preview.differences);
    } catch (error) {
      if (comparison === this.#comparison) this.#fail(error);
    } finally {
      if (comparison === this.#comparison) this._busy = "";
    }
  }

  #toggle(keys: string[], on: boolean): void {
    const next = new Set(this._selected);
    for (const key of keys) {
      if (on) next.add(key);
      else next.delete(key);
    }
    this._selected = next;
  }

  async #deploy(confirmed = false): Promise<void> {
    const comparisonId = this._preview?.comparisonId;
    if (!comparisonId) return;
    const differenceKeys = [...this._selected];

    const outcome = await this.#run(this._target, () =>
      deploy(this.#getConfig, { comparisonId, differenceKeys, confirmed }),
    );
    if (outcome?.status !== "ConfirmationRequired") return;

    this._outcome = undefined;
    if (
      await this.#confirm(this.#t("deployConfirmHeadline", this.#name(this._target)), outcome.reasons, this.#t("deployNow"))
    ) {
      await this.#deploy(true);
    }
  }

  /** Runs a deployment and shows how far it is, until the server answers. */
  async #run(target: string, start: () => Promise<DeployOutcomeDto>): Promise<DeployOutcomeDto | undefined> {
    this._busy = "deploying";
    this._error = "";
    this._outcome = undefined;
    this._running = undefined;
    const poll = setInterval(() => void this.#poll(target), POLL_MS);
    try {
      const outcome = await start();
      this._outcome = outcome;
      return outcome;
    } catch (error) {
      this.#fail(error);
      return undefined;
    } finally {
      clearInterval(poll);
      this._busy = "";
      this._running = undefined;
      const status = this._outcome?.status;
      if (status && status !== "ConfirmationRequired") {
        await this.#loadPending();
        // What was on screen is no longer the difference between the two sites.
        if (status !== "Refused" && status !== "WaitingForApproval") await this.#compare();
      }
    }
  }

  async #poll(targetEnvironmentId: string): Promise<void> {
    try {
      const [running] = await listDeployments(this.#getConfig, { targetEnvironmentId, activeOnly: true, take: 1 });
      if (this._busy === "deploying" && running) this._running = running;
    } catch {
      /* progress is a courtesy; the answer to the deployment itself is what counts */
    }
  }

  async #confirm(headline: string, reasons: string[], confirmLabel: string, danger = false): Promise<boolean> {
    try {
      await umbConfirmModal(this, {
        headline,
        content: html`<ul>
          ${reasons.map((reason) => html`<li>${reason}</li>`)}
        </ul>`,
        confirmLabel,
        color: danger ? "danger" : "positive",
      });
      return true;
    } catch {
      return false;
    }
  }

  async #decide(pending: PendingDeploymentDto, approve: boolean): Promise<void> {
    const reasons = [...pending.changes];
    if (pending.destructiveAcknowledgementRequired) reasons.push(this.#t("deployRiskDestructive"));
    if (pending.criticalAcknowledgementRequired) reasons.push(this.#t("deployRiskCritical"));
    const headline = this.#t(approve ? "deployApproveHeadline" : "deployRejectHeadline", this.#name(pending.targetEnvironmentId));
    if (!(await this.#confirm(headline, reasons, this.#t(approve ? "deployApprove" : "deployReject"), !approve))) return;

    this._busy = "deciding";
    this._error = "";
    try {
      if (approve) await approveDeployment(this.#getConfig, pending);
      else await rejectDeployment(this.#getConfig, pending.approvalRequestId, this.#t("deployRejectedReason"));
      await this.#loadPending();
    } catch (error) {
      this.#fail(error);
    } finally {
      this._busy = "";
    }
  }

  async #connect(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_CONNECT_ENVIRONMENT_MODAL, { data: { mode: "paste" } });
    } catch {
      /* closed; it may still have connected one */
    }
    await this.#load();
  }

  async #showDetails(difference: ComparisonDifferenceDto): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_DIFFERENCE_DETAILS_MODAL, {
        data: { difference, missing: [], ambiguous: [], cycles: [] },
      });
    } catch {
      /* closed */
    }
  }

  override render() {
    if (!this._environments) return html`<uui-loader-bar></uui-loader-bar>`;
    if (this._environments.length < 2) {
      return html`
        ${this.#renderError()}
        <umbfy-em-empty-state heading=${this.#t("deployNoTargetTitle")} detail=${this.#t("deployNoTargetDetail")}>
          <uui-button
            slot="actions"
            look="primary"
            label=${this.#t("connectEnvironment")}
            @click=${() => this.#connect()}
          ></uui-button>
        </umbfy-em-empty-state>
      `;
    }

    return html`
      ${this.item ? this.#renderItemPicker(this.item) : html`${this.#renderPending()} ${this.#renderPicker()}`}
      ${this.#renderError()}
      <div aria-live="polite">${this.#renderOutcome()}</div>
      ${this._busy === "deploying" ? this.#renderProgress() : this.#renderChanges()}
    `;
  }

  #renderError() {
    return this._error ? html`<p class="em-error" role="alert">${this._error}</p>` : nothing;
  }

  #renderPicker() {
    const locked = this._busy === "deploying" || this._busy === "deciding";
    const select = (label: string, value: string, other: string, pick: (id: string) => void) => html`
      <label>
        <span>${label}</span>
        <select ?disabled=${locked} @change=${(e: Event) => pick((e.target as HTMLSelectElement).value)}>
          ${value ? nothing : html`<option value="" selected>${this.#t("deployChoose")}</option>`}
          ${this._environments!.map(
            (e) => html`<option value=${e.id} ?selected=${e.id === value} ?disabled=${e.id === other}>
              ${e.type === "Local" ? e.name : `${e.name} (${e.type})`}
            </option>`,
          )}
        </select>
      </label>
    `;
    return html`
      <div class="picker em-panel">
        ${select(this.#t("deployFrom"), this._source, this._target, (id) => this.#pick(id, this._target))}
        <uui-button
          look="secondary"
          label=${this.#t("deploySwap")}
          title=${this.#t("deploySwap")}
          ?disabled=${locked || !this._target}
          @click=${() => this.#pick(this._target, this._source)}
          >⇄</uui-button
        >
        ${select(this.#t("deployTo"), this._target, this._source, (id) => this.#pick(this._source, id))}
        <uui-button
          look="secondary"
          label=${this.#t("deployCompareAgain")}
          ?disabled=${locked || !this._target || this._busy === "comparing"}
          @click=${() => this.#compare()}
        ></uui-button>
        ${this._preview
          ? html`<p class="em-meta rule">${this.#t(`deployRule${this._preview.rule}`, this.#name(this._target))}</p>`
          : nothing}
      </div>
    `;
  }

  /** From a tree there is one thing left to pick: the other site. */
  #renderItemPicker(item: DeployItem) {
    const pull = item.direction === "pull";
    const others = this._environments!.filter((e) => e.id !== (pull ? this._target : this._source));
    const value = pull ? this._source : this._target;
    const locked = this._busy === "deploying";
    const option = (label: string, checked: boolean, set: (on: boolean) => void) => html`
      <label class="check">
        <input
          type="checkbox"
          .checked=${checked}
          ?disabled=${locked}
          @change=${(e: Event) => {
            set((e.target as HTMLInputElement).checked);
            this._outcome = undefined;
            void this.#compare();
          }}
        />
        <span>${label}</span>
      </label>
    `;
    return html`
      <div class="em-panel options">
        <label class="other">
          <span>${this.#t(pull ? "deployFrom" : "deployTo")}</span>
          <select
            ?disabled=${locked}
            @change=${(e: Event) => {
              const other = (e.target as HTMLSelectElement).value;
              this.#pick(pull ? other : this._source, pull ? this._target : other);
            }}
          >
            ${value ? nothing : html`<option value="" selected>${this.#t("deployChoose")}</option>`}
            ${others.map((e) => html`<option value=${e.id} ?selected=${e.id === value}>${e.name} (${e.type})</option>`)}
          </select>
        </label>
        ${isContent(item) && !isRoot(item)
          ? option(this.#t("deployDescendants"), this._descendants, (on) => (this._descendants = on))
          : nothing}
        ${item.entityType.startsWith("document") && isContent(item)
          ? option(this.#t("deployLinkedMedia"), this._linkedMedia, (on) => (this._linkedMedia = on))
          : nothing}
        ${this._preview
          ? html`<p class="em-meta rule">${this.#t(`deployRule${this._preview.rule}`, this.#name(this._target))}</p>`
          : nothing}
      </div>
    `;
  }

  #renderProgress() {
    return html`
      <div class="em-panel" role="status">
        <strong>${this.#t("deployRunning", this.#name(this._running?.targetEnvironmentId ?? this._target))}</strong>
        ${this._running
          ? html`<umbfy-em-transfer-progress
              .deployment=${this._running}
              source-name=${this.#name(this._running.sourceEnvironmentId)}
              target-name=${this.#name(this._running.targetEnvironmentId)}
            ></umbfy-em-transfer-progress>`
          : html`<uui-loader-bar></uui-loader-bar>`}
        <p class="em-meta">${this.#t("deployRunningNote")}</p>
      </div>
    `;
  }

  #renderOutcome() {
    const outcome = this._outcome;
    if (!outcome || outcome.status === "ConfirmationRequired") return nothing;
    const verified = outcome.verification?.status;
    const tone =
      outcome.status === "Deployed" ? (verified === "Verified" ? "good" : "warn") : outcome.status === "WaitingForApproval" ? "" : "bad";
    return html`
      <div class="em-panel outcome ${tone}" data-testid="em-deploy-outcome">
        <strong>${outcome.message}</strong>
        ${outcome.reasons.length
          ? html`<ul>
              ${outcome.reasons.map((reason) => html`<li>${reason}</li>`)}
            </ul>`
          : nothing}
        ${outcome.deployment
          ? html`<a href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}>${this.#t("deployOpenActivity")}</a>`
          : nothing}
      </div>
    `;
  }

  #renderChanges() {
    if (this._busy === "comparing") {
      return html`<div class="em-panel" role="status">
        <span>${this.#t("deployComparing")}</span><uui-loader-bar></uui-loader-bar>
      </div>`;
    }

    const preview = this._preview;
    if (!preview) {
      return this._source && this._target
        ? nothing
        : html`<p class="em-muted">
            ${this.#t(this.item?.direction === "pull" ? "deployChooseSource" : "deployChooseTarget")}
          </p>`;
    }
    const refusal = preview.refusalReason
      ? html`<p class="em-panel refusal" role="note">${preview.refusalReason}</p>`
      : nothing;
    if (!preview.comparisonId) return refusal;
    if (preview.differences.length === 0) {
      return html`${refusal}
        <umbfy-em-empty-state
          heading=${this.#t("deployInSyncTitle")}
          detail=${this.item
            ? this.#t("deployItemInSync", this.item.name)
            : this.#t("deployInSyncDetail", preview.unchangedCount)}
        ></umbfy-em-empty-state>`;
    }

    return html`
      ${refusal} ${groupByKind(preview.differences).map((group) => this.#renderGroup(group.kind, group.items))}
      <div class="bar">
        <span>${this.#t("deploySelected", this._selected.size, preview.differences.length)}</span>
        <uui-button
          look="primary"
          color="positive"
          data-testid="em-deploy-button"
          label=${this.#t(preview.rule === "Approval" ? "deploySend" : "deployToTarget", this.#name(this._target))}
          ?disabled=${this._busy !== "" || this._selected.size === 0 || !!preview.refusalReason}
          @click=${() => this.#deploy()}
        ></uui-button>
      </div>
    `;
  }

  #renderGroup(kind: string, items: ComparisonDifferenceDto[]) {
    // Deletes are ticked one by one: "all" must not include them without anyone noticing.
    const keys = items.filter((d) => isDeployable(d) && d.state !== "Removed").map((d) => d.stableKey);
    const picked = keys.filter((key) => this._selected.has(key)).length;
    return html`
      <section class="em-panel group">
        <div class="em-panel-head">
          <label class="check">
            <input
              type="checkbox"
              .checked=${keys.length > 0 && picked === keys.length}
              .indeterminate=${picked > 0 && picked < keys.length}
              ?disabled=${keys.length === 0}
              @change=${(e: Event) => this.#toggle(keys, (e.target as HTMLInputElement).checked)}
            />
            <h2>${kindLabel(kind)}</h2>
          </label>
          <span class="em-meta">${items.length}</span>
        </div>
        <ul class="items">
          ${items.map(
            (item) => html`
              <li class=${this._preview?.warnings?.[item.stableKey] ? "warned" : ""}>
                <label class="check">
                  <input
                    type="checkbox"
                    .checked=${this._selected.has(item.stableKey)}
                    ?disabled=${!isDeployable(item)}
                    @change=${(e: Event) => this.#toggle([item.stableKey], (e.target as HTMLInputElement).checked)}
                  />
                  <span>${item.name}</span>
                </label>
                <span class="state ${item.state.toLowerCase()}">${this.#t(`deployState${item.state}`)}</span>
                <uui-button
                  look="default"
                  compact
                  label=${this.#t("deployDetailsOf", item.name)}
                  @click=${() => this.#showDetails(item)}
                  >${this.#t("deployDetails")}</uui-button
                >
                ${this._preview?.warnings?.[item.stableKey]
                  ? html`<p class="warning">⚠ ${this._preview.warnings[item.stableKey]}</p>`
                  : nothing}
              </li>
            `,
          )}
        </ul>
      </section>
    `;
  }

  #renderPending() {
    if (this._pending.length === 0) return nothing;
    return html`
      <section class="em-panel" data-testid="em-deploy-pending">
        <div class="em-panel-head"><h2>${this.#t("deployPendingTitle")}</h2></div>
        <ul class="items">
          ${this._pending.map((pending) => {
            const approved = pending.status === "Approved";
            const busy = this._busy !== "";
            return html`
              <li>
                <div class="what">
                  <strong
                    >${this.#name(pending.sourceEnvironmentId)} → ${this.#name(pending.targetEnvironmentId)}</strong
                  >
                  <span class="em-meta"
                    >${this.#t(
                      "deployPendingBy",
                      pending.changes.length,
                      pending.requestedBy,
                      new Date(pending.requestedUtc).toLocaleString(),
                    )}${pending.minimumApprovals > 1
                      ? html` · ${pending.receivedApprovals}/${pending.minimumApprovals}`
                      : nothing}</span
                  >
                </div>
                ${approved
                  ? html`<uui-button
                      look="primary"
                      color="positive"
                      label=${this.#t("deployNow")}
                      ?disabled=${busy}
                      @click=${() =>
                        this.#run(pending.targetEnvironmentId, () =>
                          deployApproved(this.#getConfig, pending.approvalRequestId),
                        )}
                    ></uui-button>`
                  : html`
                      <uui-button
                        look="primary"
                        label=${this.#t("deployApprove")}
                        ?disabled=${busy}
                        @click=${() => this.#decide(pending, true)}
                      ></uui-button>
                      <uui-button
                        look="secondary"
                        label=${this.#t("deployReject")}
                        ?disabled=${busy}
                        @click=${() => this.#decide(pending, false)}
                      ></uui-button>
                    `}
              </li>
            `;
          })}
        </ul>
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      :host {
        /* Keeps the bar below dialogs. */
        isolation: isolate;
        display: grid;
        gap: var(--uui-size-space-5, 18px);
        padding: 0;
      }

      .picker {
        grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr) auto;
        align-items: end;
      }

      .picker label {
        display: grid;
        gap: var(--uui-size-space-1);
        font-weight: 600;
      }

      .picker select {
        width: 100%;
      }

      .rule {
        grid-column: 1 / -1;
        margin: 0;
      }

      .items,
      .outcome ul {
        margin: 0;
        padding: 0;
        list-style: none;
      }

      .outcome ul {
        padding-left: var(--uui-size-space-5);
        list-style: disc;
      }

      .items li {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-2) 0;
      }

      .items li.warned {
        flex-wrap: wrap;
      }

      .warning {
        flex-basis: 100%;
        margin: 0;
        padding-left: calc(13px + var(--uui-size-space-3));
        font-size: var(--uui-type-small-size);
        font-weight: 600;
      }

      .other {
        display: grid;
        gap: var(--uui-size-space-1);
        font-weight: 600;
      }

      .items li + li {
        border-top: 1px solid var(--uui-color-divider-standalone);
      }

      .check {
        display: flex;
        flex: 1;
        align-items: center;
        gap: var(--uui-size-space-3);
        min-width: 0;
        overflow-wrap: anywhere;
        cursor: pointer;
      }

      .what {
        display: grid;
        flex: 1;
        min-width: 0;
      }

      .state {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .state.removed,
      .state.conflict {
        color: var(--uui-color-danger);
        font-weight: 600;
      }

      .outcome,
      .refusal {
        margin: 0;
        border-left: 4px solid var(--uui-color-border-emphasis);
      }

      .outcome.good {
        border-left-color: var(--uui-color-positive);
      }

      .outcome.warn,
      .refusal {
        border-left-color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      }

      .outcome.bad {
        border-left-color: var(--uui-color-danger);
      }

      .bar {
        position: sticky;
        bottom: 0;
        z-index: 2;
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-5);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        box-shadow: 0 -2px 10px rgba(0, 0, 0, 0.08);
      }

      @media (max-width: 767px) {
        .picker {
          grid-template-columns: 1fr;
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerDeployElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-deploy": UmbfyEnvironmentManagerDeployElement;
  }
}
