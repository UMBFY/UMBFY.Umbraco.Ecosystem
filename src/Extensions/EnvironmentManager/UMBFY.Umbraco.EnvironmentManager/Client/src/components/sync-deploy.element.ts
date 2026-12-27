import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "./compare.element.js";
import "./deploy.element.js";
import type { SyncStage, SyncStageDetail } from "./compare.element.js";

const STAGES: Array<{ stage: SyncStage; label: string; hint: string }> = [
  { stage: "select", label: "environmentManager_syncStageSelect", hint: "environmentManager_syncStageSelectHint" },
  { stage: "compare", label: "environmentManager_syncStageCompare", hint: "environmentManager_syncStageCompareHint" },
  { stage: "review", label: "environmentManager_syncStageReview", hint: "environmentManager_syncStageReviewHint" },
  { stage: "deploy", label: "environmentManager_syncStageDeploy", hint: "environmentManager_syncStageDeployHint" },
];

/**
 * Deploying: one screen by default, or the same workflow step by step for whoever wants to see the
 * dependency graph, the plan and each gate on its own.
 * Backend remains authoritative for eligibility, approvals, and execution.
 */
@customElement("umbfy-environment-manager-sync-deploy")
export class UmbfyEnvironmentManagerSyncDeployElement extends UmbLitElement {
  /** Reflects the workspace's real stage, reported by the compare surface. */
  @state() private _stage: SyncStage = "select";

  @state() private _stepByStep = false;

  #onStageChange(event: CustomEvent<SyncStageDetail>): void {
    this._stage = event.detail.stage;
  }

  /**
   * Go back to a stage already reached.
   *
   * The rail looked like four buttons and did nothing, while the workflow showed every stage at
   * once — so there was no way to re-read the differences behind a plan, and nothing to read the
   * rail as except decoration.
   */
  #goTo(stage: SyncStage): void {
    this.renderRoot
      .querySelector<HTMLElement & { showStage?: (s: SyncStage) => void }>(
        "umbfy-environment-manager-compare",
      )
      ?.showStage?.(stage);
  }

  #stageIndex(): number {
    return Math.max(
      0,
      STAGES.findIndex((s) => s.stage === this._stage),
    );
  }

  override render() {
    return html`
      <section class="environment-manager-page" data-testid="em-sync-deploy">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_syncDeployTitle")}
          subtitle=${this.localize.term("environmentManager_syncDeploySubtitle")}
        >
          <uui-button
            slot="actions"
            look="secondary"
            label=${this.localize.term(
              this._stepByStep ? "environmentManager_deployOneScreen" : "environmentManager_deployStepByStep",
            )}
            @click=${() => {
              this._stepByStep = !this._stepByStep;
              this._stage = "select";
            }}
          ></uui-button>
        </umbfy-em-page-header>

        <p class="scope" role="note">${this.localize.term("environmentManager_syncDeployScopeNote")}</p>

        ${this._stepByStep
          ? this.#renderSteps()
          : html`<umbfy-environment-manager-deploy></umbfy-environment-manager-deploy>`}
      </section>
    `;
  }

  #renderSteps() {
    return html`
        <ol class="steps" aria-label=${this.localize.term("environmentManager_syncStepsLabel")}>
          ${STAGES.map((stage, index) => {
            const current = index === this.#stageIndex();
            const passed = index < this.#stageIndex();
            return html`
              <li class=${current ? "active" : passed ? "passed" : ""} aria-current=${current ? "step" : "false"}>
                ${passed
                  ? html`<button type="button" @click=${() => this.#goTo(stage.stage)}>
                      ${this.localize.term(stage.label)}
                    </button>`
                  : html`<span>${this.localize.term(stage.label)}</span>`}
              </li>
            `;
          })}
        </ol>

        <p class="em-meta step-hint">${this.localize.term(STAGES[this.#stageIndex()].hint)}</p>

        <div class="workflow" data-stage=${this._stage}>
          <umbfy-environment-manager-compare
            embedded
            @umbfy-em-stage-change=${(event: CustomEvent<SyncStageDetail>) => this.#onStageChange(event)}
          ></umbfy-environment-manager-compare>
        </div>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      /* One note, in neutral grey. Two stacked notes with an accent border read as a pair
         of error messages before the user had done anything. */
      .scope {
        margin: 0;
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border-left: 3px solid var(--uui-color-border-emphasis, var(--uui-color-border));
        background: var(--uui-color-surface-alt, transparent);
        color: var(--uui-color-text-alt);
        line-height: 1.45;
      }

      .scope-aside {
        display: block;
        margin-top: var(--uui-size-space-1);
        font-size: var(--uui-type-small-size);
      }

      .steps {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        grid-template-columns: repeat(4, minmax(0, 1fr));
        gap: var(--uui-size-space-2);
      }

      /* Four tall, flat, light-bordered boxes read as empty input fields rather than progress.
         A step is a marker: short, with its state carried by a rule under it. */
      .steps li {
        display: grid;
        align-items: center;
        min-height: 2rem;
        padding: var(--uui-size-space-1) var(--uui-size-space-3);
        border: 0;
        border-bottom: 2px solid var(--uui-color-border);
        border-radius: 0;
        background: transparent;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      /* A finished step is a way back, not the headline. In the positive colour it outshouted the
         step the operator is actually on. */
      .steps li.passed {
        color: var(--uui-color-text);
        border-bottom-color: var(--uui-color-border-emphasis, var(--uui-color-border));
      }

      .steps li button {
        all: unset;
        cursor: pointer;
        width: 100%;
        height: 100%;
        display: flex;
        align-items: center;
      }

      .steps li button:hover,
      .steps li button:focus-visible {
        text-decoration: underline;
      }

      .steps li button:focus-visible {
        outline: 2px solid var(--uui-color-focus, currentColor);
        outline-offset: 2px;
      }

      .steps li.active {
        color: var(--uui-color-text);
        border-bottom-color: var(--uui-color-current, #3544b1);
        border-bottom-width: 3px;
        font-weight: 700;
      }

      .step-hint {
        margin: 0;
      }

      .workflow {
        min-width: 0;
      }

      @media (max-width: 767px) {
        .steps {
          grid-template-columns: 1fr 1fr;
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerSyncDeployElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-sync-deploy": UmbfyEnvironmentManagerSyncDeployElement;
  }
}
