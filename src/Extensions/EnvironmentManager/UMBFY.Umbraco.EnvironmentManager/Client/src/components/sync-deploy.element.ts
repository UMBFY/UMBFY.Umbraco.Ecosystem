import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "./compare.element.js";
import type { SyncStage, SyncStageDetail } from "./compare.element.js";

const STAGES: Array<{ stage: SyncStage; label: string; hint: string }> = [
  {
    stage: "select",
    label: "1. Select",
    hint: "Choose source and destination environments. Identical selection is blocked by the planner.",
  },
  {
    stage: "compare",
    label: "2. Compare",
    hint: "Run comparison, inspect differences, dependencies, and impact.",
  },
  {
    stage: "review",
    label: "3. Review",
    hint: "Review the server-side plan: approvals, risks, and blockers.",
  },
  {
    stage: "deploy",
    label: "4. Deploy",
    hint: "Authorize and execute. Progress reflects durable server state — closing this view does not cancel a running transfer.",
  },
];

/**
 * Guided Schema Sync & Deploy workspace.
 * Reuses the existing compare/plan/execute surface while presenting a clear step model.
 * Backend remains authoritative for eligibility, approvals, and execution.
 */
@customElement("umbfy-environment-manager-sync-deploy")
export class UmbfyEnvironmentManagerSyncDeployElement extends UmbLitElement {
  /** Reflects the workspace's real stage, reported by the compare surface. */
  @state() private _stage: SyncStage = "select";

  #onStageChange(event: CustomEvent<SyncStageDetail>): void {
    this._stage = event.detail.stage;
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
        ></umbfy-em-page-header>

        <p class="scope" role="note">
          ${this.localize.term("environmentManager_syncDeployScopeNote")}
          <span class="scope-aside">
            Free edition may restrict deployment, bootstrap, verification, recovery and advanced approvals —
            Licensing lists what is enabled.
          </span>
        </p>

        <ol class="steps" aria-label="Sync and deploy progress">
          ${STAGES.map((stage, index) => {
            const current = index === this.#stageIndex();
            const passed = index < this.#stageIndex();
            return html`
              <li class=${current ? "active" : passed ? "passed" : ""} aria-current=${current ? "step" : "false"}>
                <span>${stage.label}</span>
              </li>
            `;
          })}
        </ol>

        <p class="em-meta step-hint">${STAGES[this.#stageIndex()].hint}</p>

        <div class="workflow" data-stage=${this._stage}>
          <umbfy-environment-manager-compare
            embedded
            @umbfy-em-stage-change=${(event: CustomEvent<SyncStageDetail>) => this.#onStageChange(event)}
          ></umbfy-environment-manager-compare>
        </div>
      </section>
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

      .steps li {
        display: grid;
        align-items: center;
        min-height: 2.5rem;
        padding: 0 var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface, transparent);
        color: var(--uui-color-text-alt);
      }

      .steps li.passed {
        color: var(--uui-color-text);
        border-color: var(--uui-color-positive, var(--uui-color-border-emphasis));
      }

      .steps li.active {
        color: var(--uui-color-text);
        border-color: var(--uui-color-current, #3544b1);
        box-shadow: inset 0 -2px 0 var(--uui-color-current, #3544b1);
        font-weight: 650;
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
