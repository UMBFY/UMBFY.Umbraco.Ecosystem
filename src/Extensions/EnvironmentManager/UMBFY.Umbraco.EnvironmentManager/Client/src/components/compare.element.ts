import { css, html, nothing, customElement, property, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  createComparison,
  fetchComparisonDetail,
  formatRelativeUtc,
  type ComparisonDetailDto,
  type ComparisonDifferenceDto,
  type ComparisonSummaryDto,
} from "../api/comparisons.api.js";
import {
  fetchComparisonDependencies,
  fetchMissingDependencies,
  type DependencyAnalysisDto,
  type MissingDependencyDto,
} from "../api/dependencies.api.js";
import { fetchComparisonImpact, type ImpactAnalysisDto, type ImpactFindingDto } from "../api/impact.api.js";
import { createPromotionPlan, runPlanPreflight, type PreflightDto, type PromotionPlanDto } from "../api/plans.api.js";
import {
  approveApprovalRequest,
  fetchExecutionEligibility,
  fetchPlanApproval,
  rejectApprovalRequest,
  requestPlanApproval,
  type ApprovalRequestDto,
  type ExecutionEligibilityDto,
} from "../api/approvals.api.js";
import { executePlan, type DeploymentDto } from "../api/deployments.api.js";
import {
  listVerifications,
  verifyDeployment,
  type VerificationDto,
} from "../api/verifications.api.js";
import {
  approveRecovery,
  assessRecovery,
  createRecoveryPlan,
  executeRecovery,
  requestRecoveryApproval,
  type RecoveryApprovalDto,
  type RecoveryAssessmentDto,
  type RecoveryExecutionDto,
  type RecoveryPlanDto,
} from "../api/recovery.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { resolveActiveStage, type SyncStage } from "../ui/sync-stage.js";

export type { SyncStage } from "../ui/sync-stage.js";

/** The order the backoffice itself presents these types in. */
const KIND_ORDER = [
  "DocumentType",
  "ElementType",
  "Composition",
  "DataType",
  "Template",
  "DictionaryItem",
  "Language",
  "Domain",
];

const KIND_LABELS: Record<string, string> = {
  DocumentType: "Document Types",
  ElementType: "Element Types",
  Composition: "Compositions",
  DataType: "Data Types",
  Template: "Templates",
  DictionaryItem: "Dictionary Items",
  Language: "Languages",
  Domain: "Domains",
};

/** A type's name as an editor knows it; an unknown kind keeps its own name rather than vanishing. */
function kindLabel(kind: string): string {
  return KIND_LABELS[kind] ?? kind;
}

export type SyncStageDetail = { stage: SyncStage };
import { fetchEnvironments, fetchLatestSnapshot, type EnvironmentDto, type SnapshotDetailDto } from "../api/environments.api.js";

type StateFilter = "" | "Added" | "Modified" | "Removed" | "Conflict" | "Unchanged" | "Unknown";

@customElement("umbfy-environment-manager-compare")
export class UmbfyEnvironmentManagerCompareElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _items: EnvironmentDto[] = [];
  @state() private _sourceId = "";
  @state() private _targetId = "";
  @state() private _sourceSnapshot: SnapshotDetailDto | null = null;
  @state() private _targetSnapshot: SnapshotDetailDto | null = null;
  @state() private _comparing = false;
  @state() private _summary: ComparisonSummaryDto | null = null;
  @state() private _detail: ComparisonDetailDto | null = null;
  @state() private _stateFilter: StateFilter = "";
  @state() private _kindFilter = "";
  @state() private _search = "";
  @state() private _selected: ComparisonDifferenceDto | null = null;
  @state() private _dependencyAnalysis: DependencyAnalysisDto | null = null;
  @state() private _missingDependencies: MissingDependencyDto[] = [];
  @state() private _impact: ImpactAnalysisDto | null = null;
  @state() private _plan: PromotionPlanDto | null = null;
  @state() private _preflight: PreflightDto | null = null;
  @state() private _planning = false;
  @state() private _approval: ApprovalRequestDto | null = null;
  @state() private _eligibility: ExecutionEligibilityDto | null = null;
  @state() private _destructiveAck = false;
  @state() private _criticalAck = false;
  @state() private _rejectReason = "";
  @state() private _approving = false;
  @state() private _deployment: DeploymentDto | null = null;
  @state() private _executing = false;
  @state() private _productionConfirmed = false;
  private _lastNotifiedStage: SyncStage | "" = "";

  /**
   * A stage the operator asked to go back to, or "" to follow the work.
   *
   * The workflow shows one stage at a time now, so there has to be a way back: a plan is built
   * from a comparison, and checking it against the differences again is the obvious thing to want
   * before approving. It never runs ahead of the work — you cannot review a plan that does not
   * exist yet.
   */
  @state() private _viewStage: SyncStage | "" = "";

  /**
   * Stable keys the operator picked to promote, or empty for "everything".
   *
   * The plan endpoint has always taken `{ mode: "selected", differenceIds }` — matched against
   * each difference's StableKey — but the UI only ever sent `mode: "all"`. Promoting one document
   * type without dragging the rest along was therefore possible on the server and impossible on
   * screen.
   */
  @state() private _selectedKeys = new Set<string>();

  /** Kinds the operator collapsed, so a long category can be folded away. */
  @state() private _collapsedKinds = new Set<string>();

  /** Set when hosted inside Sync & Deploy, which already renders the page title. */
  @property({ type: Boolean })
  embedded = false;
  @state() private _verification: VerificationDto | null = null;
  @state() private _verifications: VerificationDto[] = [];
  @state() private _verifying = false;
  @state() private _verifyPhase = "";
  @state() private _recoveryAssessment: RecoveryAssessmentDto | null = null;
  @state() private _recoveryPlan: RecoveryPlanDto | null = null;
  @state() private _recoveryApproval: RecoveryApprovalDto | null = null;
  @state() private _recoveryExecution: RecoveryExecutionDto | null = null;
  @state() private _recovering = false;
  @state() private _recoveryPhase = "";
  @state() private _recoveryDestructiveAck = false;
  @state() private _recoveryCriticalAck = false;
  @state() private _recoveryProductionConfirmed = false;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }
    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = "";
    try {
      const result = await this.#withAuth((getConfig) => fetchEnvironments(getConfig, this.#abort?.signal));
      this._items = result.items;
      if (!this._sourceId && result.items[0]) this._sourceId = result.items[0].id;
      if (!this._targetId && result.items[1]) this._targetId = result.items[1].id;
      await this.#refreshFreshness();
    } catch {
      this._error = this.localize.term("environmentManager_compareLoadError");
    } finally {
      this._loading = false;
    }
  }

  async #refreshFreshness(): Promise<void> {
    this._sourceSnapshot = null;
    this._targetSnapshot = null;
    if (this._sourceId) {
      try {
        this._sourceSnapshot = await this.#withAuth((getConfig) => fetchLatestSnapshot(getConfig, this._sourceId, this.#abort?.signal));
      } catch {
        this._sourceSnapshot = null;
      }
    }
    if (this._targetId) {
      try {
        this._targetSnapshot = await this.#withAuth((getConfig) => fetchLatestSnapshot(getConfig, this._targetId, this.#abort?.signal));
      } catch {
        this._targetSnapshot = null;
      }
    }
  }

  async #onSourceChange(e: Event): Promise<void> {
    this._sourceId = (e.target as HTMLSelectElement).value;
    this._summary = null;
    this._detail = null;
    this._selected = null;
    this._dependencyAnalysis = null;
    this._missingDependencies = [];
    this._impact = null;
    await this.#refreshFreshness();
  }

  async #onTargetChange(e: Event): Promise<void> {
    this._targetId = (e.target as HTMLSelectElement).value;
    this._summary = null;
    this._detail = null;
    this._selected = null;
    this._dependencyAnalysis = null;
    this._missingDependencies = [];
    this._impact = null;
    await this.#refreshFreshness();
  }

  /**
   * Why Compare cannot run, or "" when it can.
   *
   * The button used to be disabled with nothing to say. Both selects also showed the same
   * environment on a single-environment install, because no target was chosen and the select
   * had no empty option to show for it — so the screen looked ready and refused to work.
   */
  #compareBlockedReason(): string {
    if (this._comparing) {
      return "";
    }
    if (!this._sourceId || !this._targetId) {
      return this.localize.term("environmentManager_compareChooseBoth");
    }
    if (this._sourceId === this._targetId) {
      return this.localize.term("environmentManager_compareSameEnvironment");
    }
    return "";
  }

  async #compare(): Promise<void> {
    if (!this._sourceId || !this._targetId || this._sourceId === this._targetId) {
      this._error = this.localize.term("environmentManager_compareSameEnvironment");
      return;
    }
    this._comparing = true;
    this._error = "";
    this._selected = null;
    this._plan = null;
    this._preflight = null;
    this._approval = null;
    this._eligibility = null;
    try {
      const summary = await this.#withAuth((getConfig) =>
        createComparison(
          getConfig,
          {
            sourceEnvironmentId: this._sourceId,
            targetEnvironmentId: this._targetId,
            useLatestSuccessfulSnapshots: true,
          },
          this.#abort?.signal,
        ),
      );
      this._summary = summary;
      this._stateFilter = "";
      await this.#loadDifferences();
      await this.#loadDependencies();
      await this.#loadImpact();
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
      this._summary = null;
      this._detail = null;
      this._dependencyAnalysis = null;
      this._missingDependencies = [];
      this._impact = null;
      this._plan = null;
      this._preflight = null;
      this._approval = null;
      this._eligibility = null;
    } finally {
      this._comparing = false;
    }
  }

  async #loadDependencies(): Promise<void> {
    if (!this._summary) return;
    try {
      const [analysis, missing] = await Promise.all([
        this.#withAuth((getConfig) => fetchComparisonDependencies(getConfig, this._summary!.id, this.#abort?.signal)),
        this.#withAuth((getConfig) => fetchMissingDependencies(getConfig, this._summary!.id, this.#abort?.signal)),
      ]);
      this._dependencyAnalysis = analysis;
      this._missingDependencies = missing.items;
    } catch {
      this._dependencyAnalysis = null;
      this._missingDependencies = [];
    }
  }

  async #loadImpact(): Promise<void> {
    if (!this._summary) return;
    try {
      this._impact = await this.#withAuth((getConfig) =>
        fetchComparisonImpact(getConfig, this._summary!.id, this.#abort?.signal),
      );
    } catch {
      this._impact = null;
    }
  }

  /** Differences by Umbraco type, in the order the backoffice presents those types. */
  #groupedDifferences(): Array<[string, ComparisonDifferenceDto[]]> {
    const byKind = new Map<string, ComparisonDifferenceDto[]>();
    for (const d of this._detail?.differences ?? []) {
      const list = byKind.get(d.kind);
      if (list) list.push(d);
      else byKind.set(d.kind, [d]);
    }
    return [...byKind.entries()].sort(
      (a, b) => KIND_ORDER.indexOf(a[0]) - KIND_ORDER.indexOf(b[0]) || a[0].localeCompare(b[0]),
    );
  }

  #toggleKey(key: string, on: boolean): void {
    const next = new Set(this._selectedKeys);
    if (on) next.add(key);
    else next.delete(key);
    this._selectedKeys = next;
  }

  #toggleKind(items: ComparisonDifferenceDto[], on: boolean): void {
    const next = new Set(this._selectedKeys);
    for (const d of items) {
      if (on) next.add(d.stableKey);
      else next.delete(d.stableKey);
    }
    this._selectedKeys = next;
  }

  #toggleCollapsed(kind: string): void {
    const next = new Set(this._collapsedKinds);
    if (next.has(kind)) next.delete(kind);
    else next.add(kind);
    this._collapsedKinds = next;
  }

  #renderGroup(kind: string, items: ComparisonDifferenceDto[]) {
    const collapsed = this._collapsedKinds.has(kind);
    const chosen = items.filter((d) => this._selectedKeys.has(d.stableKey)).length;
    const changed = items.filter((d) => d.state !== "Unchanged").length;

    return html`
      <section class="group">
        <header class="group-head">
          <label class="group-pick">
            <input
              type="checkbox"
              .checked=${chosen === items.length && items.length > 0}
              .indeterminate=${chosen > 0 && chosen < items.length}
              @change=${(e: Event) => this.#toggleKind(items, (e.target as HTMLInputElement).checked)}
            />
            <span class="group-name">${kindLabel(kind)}</span>
          </label>
          <span class="group-counts">
            ${changed > 0
              ? html`<span class="group-changed">${changed} ${this.localize.term("environmentManager_compareChanged")}</span>`
              : nothing}
            <span class="em-meta">${items.length}</span>
          </span>
          <button
            type="button"
            class="group-toggle"
            aria-expanded=${collapsed ? "false" : "true"}
            @click=${() => this.#toggleCollapsed(kind)}
          >
            ${collapsed ? "▸" : "▾"}
          </button>
        </header>
        ${collapsed
          ? nothing
          : html`
              <ul class="diff-list">
                ${repeat(
                  items,
                  (d) => `${d.kind}:${d.stableKey}`,
                  (d) => {
                    const finding = this.#findingFor(d);
                    return html`
                      <li>
                        <input
                          type="checkbox"
                          aria-label=${d.name}
                          .checked=${this._selectedKeys.has(d.stableKey)}
                          @change=${(e: Event) =>
                            this.#toggleKey(d.stableKey, (e.target as HTMLInputElement).checked)}
                        />
                        <button
                          type="button"
                          class=${this._selected?.stableKey === d.stableKey && this._selected?.kind === d.kind ? "active" : ""}
                          @click=${() => {
                            this._selected = d;
                          }}
                        >
                          <span class="badge ${d.state.toLowerCase()}" aria-label=${d.state}>${this.#stateLabel(d.state)}</span>
                          ${finding
                            ? html`<span class="risk ${finding.riskLevel.toLowerCase()}" aria-label=${finding.riskLevel}
                                >${finding.riskLevel}${finding.blocksAutomaticPlanning ? " · BLOCKING" : ""}</span
                              >`
                            : nothing}
                          <strong>${d.name}</strong>
                        </button>
                      </li>
                    `;
                  },
                )}
              </ul>
            `}
      </section>
    `;
  }

  async #createPlan(): Promise<void> {
    if (!this._summary) return;
    this._planning = true;
    this._plan = null;
    this._preflight = null;
    this._approval = null;
    this._eligibility = null;
    try {
      this._plan = await this.#withAuth((getConfig) =>
        this._selectedKeys.size > 0
          ? createPromotionPlan(getConfig, this._summary!.id, "selected", [...this._selectedKeys], this.#abort?.signal)
          : createPromotionPlan(getConfig, this._summary!.id, "all", [], this.#abort?.signal),
      );
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    } finally {
      this._planning = false;
    }
  }

  async #runPreflight(): Promise<void> {
    if (!this._plan) return;
    try {
      this._preflight = await this.#withAuth((getConfig) =>
        runPlanPreflight(getConfig, this._plan!.id, this.#abort?.signal),
      );
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    }
  }

  async #requestApproval(): Promise<void> {
    if (!this._plan) return;
    try {
      if (!this._preflight) {
        await this.#runPreflight();
      }
      this._approval = await this.#withAuth((getConfig) =>
        requestPlanApproval(getConfig, this._plan!.id, this.#abort?.signal),
      );
      await this.#refreshEligibility();
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    }
  }

  async #approve(): Promise<void> {
    if (!this._approval) return;
    if (this._approval.destructiveAcknowledgementRequired && !this._destructiveAck) return;
    if (this._approval.criticalAcknowledgementRequired && !this._criticalAck) return;
    this._approving = true;
    try {
      this._approval = await this.#withAuth((getConfig) =>
        approveApprovalRequest(
          getConfig,
          this._approval!.id,
          {
            destructiveAcknowledged: this._destructiveAck,
            criticalRiskAcknowledged: this._criticalAck,
          },
          this.#abort?.signal,
        ),
      );
      await this.#refreshEligibility();
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    } finally {
      this._approving = false;
    }
  }

  async #reject(): Promise<void> {
    if (!this._approval || !this._rejectReason.trim()) return;
    try {
      this._approval = await this.#withAuth((getConfig) =>
        rejectApprovalRequest(getConfig, this._approval!.id, this._rejectReason.trim(), this.#abort?.signal),
      );
      await this.#refreshEligibility();
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    }
  }

  async #execute(): Promise<void> {
    if (!this._plan || this._eligibility?.status !== "Eligible") return;
    this._executing = true;
    this._error = "";
    this._verification = null;
    this._verifications = [];
    this._verifyPhase = "";
    this.#resetRecoveryState();
    try {
      this._deployment = await this.#withAuth((getConfig) =>
        executePlan(getConfig, this._plan!.id, this._productionConfirmed, this.#abort?.signal),
      );
      await this.#refreshEligibility();
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    } finally {
      this._executing = false;
    }
  }

  async #verify(): Promise<void> {
    if (!this._deployment) return;
    this._verifying = true;
    this._error = "";
    try {
      this._verifyPhase = this.localize.term("environmentManager_verifyPhaseCapture");
      await Promise.resolve();
      this._verifyPhase = this.localize.term("environmentManager_verifyPhasePlanned");
      await Promise.resolve();
      this._verifyPhase = this.localize.term("environmentManager_verifyPhaseUnexpected");
      await Promise.resolve();
      this._verifyPhase = this.localize.term("environmentManager_verifyPhaseDependencies");
      this._verification = await this.#withAuth((getConfig) =>
        verifyDeployment(getConfig, this._deployment!.id, this.#abort?.signal),
      );
      this._verifications = await this.#withAuth((getConfig) =>
        listVerifications(getConfig, this._deployment!.id, this.#abort?.signal),
      );
      this._verifyPhase = "";
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_verifyFailed");
      this._verifyPhase = "";
    } finally {
      this._verifying = false;
    }
  }

  #resetRecoveryState(): void {
    this._recoveryAssessment = null;
    this._recoveryPlan = null;
    this._recoveryApproval = null;
    this._recoveryExecution = null;
    this._recoveryPhase = "";
    this._recoveryDestructiveAck = false;
    this._recoveryCriticalAck = false;
    this._recoveryProductionConfirmed = false;
  }

  #shouldOfferRecovery(): boolean {
    if (!this._deployment) return false;
    const status = this._deployment.status;
    if (status === "PartiallyApplied" || status === "Failed") return true;
    if (status === "Succeeded") {
      const v = this._verification?.status;
      return v === "Mismatch" || v === "Incomplete" || v === "Failed" || !v;
    }
    return true;
  }

  #recoveryEligible(status: string): boolean {
    return status === "Eligible" || status === "EligibleWithWarnings";
  }

  async #assessRecovery(): Promise<void> {
    if (!this._deployment) return;
    this._recovering = true;
    this._error = "";
    this._recoveryPlan = null;
    this._recoveryApproval = null;
    this._recoveryExecution = null;
    try {
      this._recoveryPhase = this.localize.term("environmentManager_recoveryPhaseAssess");
      this._recoveryAssessment = await this.#withAuth((getConfig) =>
        assessRecovery(getConfig, this._deployment!.id, this.#abort?.signal),
      );
      this._recoveryPhase = "";
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_recoveryFailed");
      this._recoveryPhase = "";
    } finally {
      this._recovering = false;
    }
  }

  async #createRecoveryPlan(): Promise<void> {
    if (!this._recoveryAssessment || !this.#recoveryEligible(this._recoveryAssessment.status)) return;
    this._recovering = true;
    this._error = "";
    try {
      this._recoveryPhase = this.localize.term("environmentManager_recoveryPhasePlan");
      this._recoveryPlan = await this.#withAuth((getConfig) =>
        createRecoveryPlan(getConfig, this._recoveryAssessment!.id, this.#abort?.signal),
      );
      this._recoveryApproval = null;
      this._recoveryExecution = null;
      this._recoveryPhase = "";
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_recoveryFailed");
      this._recoveryPhase = "";
    } finally {
      this._recovering = false;
    }
  }

  async #requestRecoveryApproval(): Promise<void> {
    if (!this._recoveryPlan) return;
    this._recovering = true;
    this._error = "";
    try {
      this._recoveryPhase = this.localize.term("environmentManager_recoveryPhaseApprove");
      this._recoveryApproval = await this.#withAuth((getConfig) =>
        requestRecoveryApproval(getConfig, this._recoveryPlan!.id, this.#abort?.signal),
      );
      this._recoveryPhase = "";
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_recoveryFailed");
      this._recoveryPhase = "";
    } finally {
      this._recovering = false;
    }
  }

  async #approveRecovery(): Promise<void> {
    if (!this._recoveryApproval || this._recoveryApproval.status !== "Pending") return;
    this._recovering = true;
    this._error = "";
    try {
      this._recoveryPhase = this.localize.term("environmentManager_recoveryPhaseApprove");
      this._recoveryApproval = await this.#withAuth((getConfig) =>
        approveRecovery(
          getConfig,
          this._recoveryApproval!.id,
          {
            destructiveAcknowledged: this._recoveryDestructiveAck,
            criticalAcknowledged: this._recoveryCriticalAck,
          },
          this.#abort?.signal,
        ),
      );
      this._recoveryPhase = "";
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_recoveryFailed");
      this._recoveryPhase = "";
    } finally {
      this._recovering = false;
    }
  }

  async #executeRecovery(): Promise<void> {
    if (!this._recoveryPlan || this._recoveryApproval?.status !== "Approved") return;
    this._recovering = true;
    this._error = "";
    try {
      this._recoveryPhase = this.localize.term("environmentManager_recoveryPhaseExecute");
      this._recoveryExecution = await this.#withAuth((getConfig) =>
        executeRecovery(
          getConfig,
          this._recoveryPlan!.id,
          this._recoveryProductionConfirmed,
          this.#abort?.signal,
        ),
      );
      this._recoveryPhase = this.localize.term("environmentManager_recoveryPhaseVerify");
      await Promise.resolve();
      this._recoveryPhase = "";
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_recoveryFailed");
      this._recoveryPhase = "";
    } finally {
      this._recovering = false;
    }
  }

  #verificationStatusLabel(status: string): string {
    switch (status) {
      case "Verified":
        return this.localize.term("environmentManager_verifyStatusVerified");
      case "VerifiedWithWarnings":
        return this.localize.term("environmentManager_verifyStatusWarnings");
      case "Mismatch":
        return this.localize.term("environmentManager_verifyStatusMismatch");
      case "Incomplete":
        return this.localize.term("environmentManager_verifyStatusIncomplete");
      case "Failed":
        return this.localize.term("environmentManager_verifyStatusFailed");
      default:
        return status;
    }
  }

  #recoveryExecutionStatusLabel(status: string): string {
    switch (status) {
      case "Restored":
        return this.localize.term("environmentManager_recoveryStatusRestored");
      case "PartiallyRestored":
        return this.localize.term("environmentManager_recoveryStatusPartial");
      case "Failed":
        return this.localize.term("environmentManager_recoveryStatusFailed");
      default:
        return status;
    }
  }

  async #refreshEligibility(): Promise<void> {
    if (!this._plan) return;
    try {
      this._eligibility = await this.#withAuth((getConfig) =>
        fetchExecutionEligibility(getConfig, this._plan!.id, this.#abort?.signal),
      );
      this._approval = await this.#withAuth((getConfig) =>
        fetchPlanApproval(getConfig, this._plan!.id, this.#abort?.signal),
      );
    } catch {
      // optional
    }
  }

  #findingFor(d: ComparisonDifferenceDto): ImpactFindingDto | undefined {
    return this._impact?.findings.find((f) => f.differenceStableKey === d.stableKey && f.differenceState === d.state);
  }

  async #loadDifferences(): Promise<void> {
    if (!this._summary) return;
    this._detail = await this.#withAuth((getConfig) =>
      fetchComparisonDetail(
        getConfig,
        this._summary!.id,
        {
          state: this._stateFilter || undefined,
          kind: this._kindFilter || undefined,
          search: this._search || undefined,
          skip: 0,
          take: 100,
        },
        this.#abort?.signal,
      ),
    );
  }

  async #onFilterChange(): Promise<void> {
    try {
      await this.#loadDifferences();
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
    }
  }

  #envName(id: string): string {
    return this._items.find((i) => i.id === id)?.name ?? id;
  }

  #stateLabel(state: string): string {
    switch (state) {
      case "Added":
        return "+";
      case "Removed":
        return "−";
      case "Modified":
        return "~";
      case "Conflict":
        return "!";
      case "Unchanged":
        return "=";
      default:
        return "?";
    }
  }

  /**
   * Workflow stage derived from real state, so the Sync & Deploy stepper reflects what the
   * server has actually accepted rather than a click the user made.
   */
  get #stage(): SyncStage {
    if (this._deployment || this._executing) {
      return "deploy";
    }

    if (this._plan) {
      return "review";
    }

    if (this._summary) {
      return "compare";
    }

    return "select";
  }

  /** The stage on screen: where the work has reached, or an earlier one the operator went back to. */
  get #activeStage(): SyncStage {
    return resolveActiveStage(this.#stage, this._viewStage);
  }

  /** Show an earlier stage. Called by the stepper in the Sync & Deploy shell. */
  showStage(stage: SyncStage): void {
    this._viewStage = stage === this.#stage ? "" : stage;
  }

  override updated(): void {
    // The stepper has to follow what is on screen, not race ahead of it.
    const stage = this.#activeStage;
    if (stage === this._lastNotifiedStage) {
      return;
    }

    this._lastNotifiedStage = stage;
    this.dispatchEvent(
      new CustomEvent<SyncStageDetail>("umbfy-em-stage-change", {
        detail: { stage },
        bubbles: true,
        composed: true,
      }),
    );
  }

  override render() {
    if (this._loading) {
      return html`<p>${this.localize.term("environmentManager_compareLoading")}</p>`;
    }

    return html`
      <section class="shell">
        <header>
          ${this.embedded
            ? nothing
            : html`<h1>${this.localize.term("environmentManager_compareTitle")}</h1>`}
          ${this.embedded
            ? nothing
            : html`<p>${this.localize.term("environmentManager_compareSubtitle")}</p>`}
          ${this._items.length < 2
            ? nothing
            : html`<p class="readonly">${this.localize.term("environmentManager_compareReadOnly")}</p>`}
        </header>

        ${this.#activeStage !== "select" && this._summary
          ? html`
              <div class="context-bar">
                <span class="context-pair">
                  <strong>${this.#envName(this._summary.sourceEnvironmentId)}</strong>
                  <span aria-hidden="true">→</span>
                  <strong>${this.#envName(this._summary.targetEnvironmentId)}</strong>
                </span>
                <uui-button
                  look="secondary"
                  compact
                  label=${this.localize.term("environmentManager_compareChangeEnvironments")}
                  @click=${() => this.showStage("select")}
                ></uui-button>
              </div>
            `
          : nothing}

        ${this.#activeStage !== "select"
          ? nothing
          : this._items.length < 2
          ? html`
              <div class="needs-peer" data-testid="compare-needs-peer">
                <strong>${this.localize.term("environmentManager_compareNeedsPeerTitle")}</strong>
                <p>${this.localize.term("environmentManager_compareNeedsPeerDetail")}</p>
                <uui-button
                  look="primary"
                  href=${`${UMBFY_EM_SECTION_PATH}/view/environments`}
                  label=${this.localize.term("environmentManager_connectEnvironment")}
                ></uui-button>
              </div>
            `
          : html`
        <div class="selectors">
          <label>
            <span>${this.localize.term("environmentManager_compareSource")}</span>
            <select .value=${this._sourceId} @change=${this.#onSourceChange}>
              <option value="">${this.localize.term("environmentManager_compareChoose")}</option>
              ${repeat(
                this._items,
                (e) => e.id,
                (e) => html`<option value=${e.id}>${e.name}</option>`,
              )}
            </select>
            <small>
              ${this._sourceSnapshot
                ? html`${this.localize.term("environmentManager_compareSnapshotFreshness")}:
                  ${formatRelativeUtc(this._sourceSnapshot.capturedUtc)}`
                : this.localize.term("environmentManager_snapshotNone")}
            </small>
          </label>

          <div class="arrow" aria-hidden="true">→</div>

          <label>
            <span>${this.localize.term("environmentManager_compareTarget")}</span>
            <select .value=${this._targetId} @change=${this.#onTargetChange}>
              <option value="">${this.localize.term("environmentManager_compareChoose")}</option>
              ${repeat(
                this._items,
                (e) => e.id,
                (e) => html`<option value=${e.id}>${e.name}</option>`,
              )}
            </select>
            <small>
              ${this._targetSnapshot
                ? html`${this.localize.term("environmentManager_compareSnapshotFreshness")}:
                  ${formatRelativeUtc(this._targetSnapshot.capturedUtc)}`
                : this.localize.term("environmentManager_snapshotNone")}
            </small>
          </label>
        </div>

        <div class="actions">
          <uui-button
            look="primary"
            label=${this.localize.term("environmentManager_compareAction")}
            ?disabled=${this.#compareBlockedReason() !== ""}
            @click=${() => void this.#compare()}
          ></uui-button>
          ${this.#compareBlockedReason()
            ? html`<small class="blocked-why">${this.#compareBlockedReason()}</small>`
            : nothing}
        </div>
        `}

        ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}

        ${this._summary
          ? html`
              <section class="results" aria-live="polite">
                <h2 class="visually-hidden">
                  ${this.#envName(this._summary.sourceEnvironmentId)} → ${this.#envName(this._summary.targetEnvironmentId)}
                </h2>
                ${this.#activeStage !== "compare"
                  ? nothing
                  : html`
                <ul class="summary" aria-label=${this.localize.term("environmentManager_compareSummary")}>
                  ${[
                    { state: "added", sign: "+", label: "Added", value: this._summary.added },
                    { state: "modified", sign: "~", label: "Modified", value: this._summary.modified },
                    { state: "removed", sign: "−", label: "Removed", value: this._summary.removed },
                    { state: "conflict", sign: "!", label: "Conflicts", value: this._summary.conflict },
                    { state: "unchanged", sign: "=", label: "Unchanged", value: this._summary.unchanged },
                  ].map(
                    (s) => html`
                      <li class="stat state-${s.state}" ?data-zero=${s.value === 0}>
                        <span class="badge ${s.state}" aria-hidden="true">${s.sign}</span>
                        <span class="stat-value">${s.value}</span>
                        <span class="stat-label">${s.label}</span>
                      </li>
                    `,
                  )}
                </ul>

                ${this._impact
                  ? html`
                      <div class="impact-summary" aria-label=${this.localize.term("environmentManager_impactSummary")}>
                        <p>
                          <strong>${this.localize.term("environmentManager_impactOverallRisk")}:</strong>
                          ${this._impact.summary.overallRisk}
                          · ${this.localize.term("environmentManager_impactPlanning")}:
                          ${this._impact.summary.planningReadiness}
                        </p>
                        <ul>
                          <li>Blocking ${this._impact.summary.blocking}</li>
                          <li>Critical ${this._impact.summary.critical}</li>
                          <li>High ${this._impact.summary.high}</li>
                          <li>Medium ${this._impact.summary.medium}</li>
                          <li>Low ${this._impact.summary.low}</li>
                          <li>Info ${this._impact.summary.info}</li>
                        </ul>
                        ${this._impact.summary.planningReadiness === "Blocked"
                          ? html`<p class="error" role="alert">${this.localize.term("environmentManager_planBlocked")}</p>`
                          : html`
                              <uui-button
                                look="secondary"
                                label=${this.localize.term("environmentManager_planCreate")}
                                ?disabled=${this._planning}
                                @click=${() => void this.#createPlan()}
                              ></uui-button>
                            `}
                      </div>
                    `
                  : nothing}

                `}

                ${this.#activeStage === "compare" || !this._plan
                  ? nothing
                  : html`
                      <div class="plan-summary" aria-label=${this.localize.term("environmentManager_planTitle")}>
                        <h3>${this.localize.term("environmentManager_planTitle")}</h3>
                        <p>
                          ${this.localize.term("environmentManager_planStatus")}: ${this._plan.status}
                          · ${this.localize.term("environmentManager_planSteps")}: ${this._plan.summary.totalSteps}
                          · Risk: ${this._plan.summary.overallRisk}
                        </p>
                        <p class="readonly">${this.localize.term("environmentManager_planNoDeploy")}</p>
                        ${this._plan.status === "Stale"
                          ? html`<p class="error" role="alert">${this.localize.term("environmentManager_planStale")}</p>`
                          : nothing}
                        <ol>
                          ${repeat(
                            this._plan.steps,
                            (s) => s.id,
                            (s) => html`
                              <li>
                                <strong>${s.operation}</strong> ${s.displayName}
                                · Risk ${s.riskLevel}
                                ${s.destructive ? " · DESTRUCTIVE" : ""}
                                <br />
                                <small>
                                  ${s.selectionReason === "UserSelected" || s.selectionReason === "FullComparison"
                                    ? this.localize.term("environmentManager_planSelectedByYou")
                                    : this.localize.term("environmentManager_planRequiredDependency")}
                                </small>
                              </li>
                            `,
                          )}
                        </ol>
                        <uui-button
                          look="secondary"
                          label=${this.localize.term("environmentManager_planPreflight")}
                          @click=${() => void this.#runPreflight()}
                        ></uui-button>
                        ${this._preflight
                          ? html`
                              <ul>
                                ${repeat(
                                  this._preflight.checks,
                                  (c) => c.code,
                                  (c) => html`<li>${c.name}: ${c.status}</li>`,
                                )}
                              </ul>
                              <p>Preflight: ${this._preflight.status}</p>
                            `
                          : nothing}
                        <div class="approval-panel" aria-label=${this.localize.term("environmentManager_approvalTitle")}>
                          <h4>${this.localize.term("environmentManager_approvalTitle")}</h4>
                          <p class="readonly">${this.localize.term("environmentManager_approvalNoExecute")}</p>
                          ${!this._approval
                            ? html`
                                <uui-button
                                  look="primary"
                                  label=${this.localize.term("environmentManager_approvalRequest")}
                                  ?disabled=${this._plan.status === "Blocked" || this._plan.status === "Stale"}
                                  @click=${() => void this.#requestApproval()}
                                ></uui-button>
                              `
                            : html`
                                <p>
                                  <strong>${this._approval.status}</strong>
                                  · ${this.localize.term("environmentManager_approvalFingerprint")}:
                                  <code>${this._approval.planFingerprint.slice(0, 16)}…</code>
                                </p>
                                <p>
                                  ${this._approval.receivedApprovals}/${this._approval.requiredApprovals}
                                  · Risk ${this._approval.overallRisk}
                                  · Destructive ${this._approval.destructiveSteps}
                                </p>
                                ${this._approval.status === "Invalidated"
                                  ? html`<p class="error" role="alert">
                                      ${this.localize.term("environmentManager_approvalInvalidated")}
                                      ${this._approval.invalidationReason
                                        ? html` — ${this._approval.invalidationReason}`
                                        : nothing}
                                    </p>`
                                  : nothing}
                                ${this._approval.status === "Pending"
                                  ? html`
                                      ${this._approval.selfApprovalAllowed
                                        ? nothing
                                        : html`<p class="readonly">
                                            ${this.localize.term("environmentManager_approvalSelfNotAllowed")}
                                          </p>`}
                                      ${this._approval.destructiveAcknowledgementRequired
                                        ? html`<label>
                                            <input
                                              type="checkbox"
                                              .checked=${this._destructiveAck}
                                              @change=${(e: Event) => {
                                                this._destructiveAck = (e.target as HTMLInputElement).checked;
                                              }}
                                            />
                                            ${this.localize.term("environmentManager_approvalDestructiveAck")}
                                          </label>`
                                        : nothing}
                                      ${this._approval.criticalAcknowledgementRequired
                                        ? html`<label>
                                            <input
                                              type="checkbox"
                                              .checked=${this._criticalAck}
                                              @change=${(e: Event) => {
                                                this._criticalAck = (e.target as HTMLInputElement).checked;
                                              }}
                                            />
                                            ${this.localize.term("environmentManager_approvalCriticalAck")}
                                          </label>`
                                        : nothing}
                                      <uui-button
                                        look="primary"
                                        label=${this.localize.term("environmentManager_approvalApprove")}
                                        ?disabled=${this._approving ||
                                        (this._approval.destructiveAcknowledgementRequired && !this._destructiveAck) ||
                                        (this._approval.criticalAcknowledgementRequired && !this._criticalAck)}
                                        @click=${() => void this.#approve()}
                                      ></uui-button>
                                      <label>
                                        ${this.localize.term("environmentManager_approvalRejectReason")}
                                        <input
                                          type="text"
                                          .value=${this._rejectReason}
                                          @input=${(e: Event) => {
                                            this._rejectReason = (e.target as HTMLInputElement).value;
                                          }}
                                        />
                                      </label>
                                      <uui-button
                                        look="secondary"
                                        label=${this.localize.term("environmentManager_approvalReject")}
                                        ?disabled=${!this._rejectReason.trim()}
                                        @click=${() => void this.#reject()}
                                      ></uui-button>
                                    `
                                  : nothing}
                                <h5>${this.localize.term("environmentManager_approvalHistory")}</h5>
                                <ul>
                                  ${repeat(
                                    this._approval.events,
                                    (e) => e.id,
                                    (e) => html`<li>${e.kind} — ${e.actor}${e.reason ? `: ${e.reason}` : ""}</li>`,
                                  )}
                                </ul>
                              `}
                          ${this._eligibility
                            ? html`<p>
                                ${this.localize.term("environmentManager_approvalEligibility")}:
                                <strong>${this._eligibility.status}</strong>
                              </p>`
                            : nothing}
                          ${this._eligibility?.status === "Eligible"
                            ? html`
                                <div class="execute-panel">
                                  <h4>${this.localize.term("environmentManager_executeTitle")}</h4>
                                  <p class="readonly">${this.localize.term("environmentManager_executeNoRollback")}</p>
                                  <label>
                                    <input
                                      type="checkbox"
                                      .checked=${this._productionConfirmed}
                                      @change=${(e: Event) => {
                                        this._productionConfirmed = (e.target as HTMLInputElement).checked;
                                      }}
                                    />
                                    ${this.localize.term("environmentManager_executeConfirmProduction")}
                                  </label>
                                  <uui-button
                                    look="primary"
                                    label=${this.localize.term("environmentManager_executeAction")}
                                    ?disabled=${this._executing}
                                    @click=${() => void this.#execute()}
                                  ></uui-button>
                                </div>
                              `
                            : nothing}
                          ${this._deployment
                            ? html`
                                <div class="deployment-panel">
                                  <p>
                                    <strong
                                      >${this._deployment.status === "Succeeded"
                                        ? this.localize.term("environmentManager_executeSucceeded")
                                        : this._deployment.status === "PartiallyApplied"
                                          ? this.localize.term("environmentManager_executePartial")
                                          : this._deployment.status === "Failed"
                                            ? this.localize.term("environmentManager_executeFailed")
                                            : this._deployment.status}</strong
                                    >
                                    · ${this._deployment.succeededSteps}/${this._deployment.totalSteps}
                                  </p>
                                  <ul>
                                    ${repeat(
                                      this._deployment.steps,
                                      (s) => s.id,
                                      (s) => html`<li>${s.sequence}. ${s.status} ${s.operation} ${s.displayName}</li>`,
                                    )}
                                  </ul>
                                  ${this._deployment.failureMessage
                                    ? html`<p class="error">${this._deployment.failureMessage}</p>`
                                    : nothing}
                                  <div class="verify-panel">
                                    <h4>${this.localize.term("environmentManager_verifyTitle")}</h4>
                                    <p class="readonly">${this.localize.term("environmentManager_verifyNoRepair")}</p>
                                    <p class="readonly">${this.localize.term("environmentManager_verifyIndependent")}</p>
                                    <uui-button
                                      look="secondary"
                                      label=${this._verification
                                        ? this.localize.term("environmentManager_verifyAgain")
                                        : this.localize.term("environmentManager_verifyAction")}
                                      ?disabled=${this._verifying}
                                      @click=${() => void this.#verify()}
                                    ></uui-button>
                                    ${this._verifying && this._verifyPhase
                                      ? html`<p class="meta">${this._verifyPhase}</p>`
                                      : nothing}
                                    ${this._verification
                                      ? html`
                                          <div class="verify-result">
                                            <p>
                                              <strong>${this.#verificationStatusLabel(this._verification.status)}</strong>
                                              · ${this._verification.summary.matched}/${this._verification.summary.totalPlannedSteps}
                                              ${this.localize.term("environmentManager_verifyMatched")}
                                            </p>
                                            <ul>
                                              <li>
                                                ${this.localize.term("environmentManager_verifyMismatched")}:
                                                ${this._verification.summary.mismatched}
                                              </li>
                                              <li>
                                                ${this.localize.term("environmentManager_verifyUnexpected")}:
                                                ${this._verification.summary.unexpectedAdded +
                                                this._verification.summary.unexpectedModified +
                                                this._verification.summary.unexpectedRemoved}
                                              </li>
                                              <li>
                                                ${this.localize.term("environmentManager_verifyDependencies")}:
                                                ${this._verification.summary.dependencyIssues}
                                              </li>
                                              <li>
                                                ${this.localize.term("environmentManager_verifyNotExecuted")}:
                                                ${this._verification.summary.notExecuted}
                                              </li>
                                            </ul>
                                            ${this._verification.unexpectedChanges?.length
                                              ? html`
                                                  <p>
                                                    <strong
                                                      >${this.localize.term("environmentManager_verifyUnexpectedChanges")}</strong
                                                    >
                                                  </p>
                                                  <ul>
                                                    ${repeat(
                                                      this._verification.unexpectedChanges,
                                                      (u) => `${u.kind}:${u.identity}`,
                                                      (u) => html`<li>${u.kind} ${u.displayName}</li>`,
                                                    )}
                                                  </ul>
                                                `
                                              : nothing}
                                            ${this._verification.findings?.length
                                              ? html`
                                                  <p>
                                                    <strong>${this.localize.term("environmentManager_verifyFindings")}</strong>
                                                  </p>
                                                  <ul>
                                                    ${repeat(
                                                      this._verification.findings,
                                                      (f) => `${f.code}:${f.identity ?? ""}:${f.message}`,
                                                      (f) => html`<li><code>${f.code}</code> ${f.message}</li>`,
                                                    )}
                                                  </ul>
                                                `
                                              : nothing}
                                            ${this._verification.failureMessage
                                              ? html`<p class="error">${this._verification.failureMessage}</p>`
                                              : nothing}
                                            ${this._verifications.length
                                              ? html`
                                                  <p>
                                                    <strong>${this.localize.term("environmentManager_verifyHistory")}</strong>
                                                  </p>
                                                  <ul>
                                                    ${repeat(
                                                      this._verifications,
                                                      (v) => v.id,
                                                      (v) =>
                                                        html`<li>
                                                          ${this.#verificationStatusLabel(v.status)} ·
                                                          ${formatRelativeUtc(v.startedUtc)} ·
                                                          ${v.summary.matched}/${v.summary.totalPlannedSteps}
                                                        </li>`,
                                                    )}
                                                  </ul>
                                                `
                                              : nothing}
                                          </div>
                                        `
                                      : nothing}
                                  </div>
                                  ${this.#shouldOfferRecovery()
                                    ? html`
                                        <div class="recovery-panel">
                                          <h4>${this.localize.term("environmentManager_recoveryTitle")}</h4>
                                          <p class="readonly">${this.localize.term("environmentManager_recoveryManagedOnly")}</p>
                                          <uui-button
                                            look="secondary"
                                            label=${this.localize.term("environmentManager_recoveryAssess")}
                                            ?disabled=${this._recovering}
                                            @click=${() => void this.#assessRecovery()}
                                          ></uui-button>
                                          ${this._recovering && this._recoveryPhase
                                            ? html`<p class="meta">${this._recoveryPhase}</p>`
                                            : nothing}
                                          ${this._recoveryAssessment
                                            ? html`
                                                <div class="recovery-result">
                                                  <p>
                                                    <strong>${this._recoveryAssessment.status}</strong>
                                                    · ${this.localize.term("environmentManager_recoveryReadiness")}
                                                  </p>
                                                  <ul>
                                                    <li>
                                                      ${this.localize.term("environmentManager_recoveryApplied")}:
                                                      ${this._recoveryAssessment.summary.appliedCount}
                                                    </li>
                                                    <li>
                                                      ${this.localize.term("environmentManager_recoveryUnapplied")}:
                                                      ${this._recoveryAssessment.summary.unappliedCount}
                                                    </li>
                                                    <li>
                                                      ${this.localize.term("environmentManager_recoverySubsequent")}:
                                                      ${this._recoveryAssessment.summary.subsequentCount}
                                                    </li>
                                                    <li>
                                                      ${this.localize.term("environmentManager_recoveryConflicts")}:
                                                      ${this._recoveryAssessment.summary.conflictCount}
                                                    </li>
                                                  </ul>
                                                  ${this._recoveryAssessment.findings?.length
                                                    ? html`
                                                        <p>
                                                          <strong
                                                            >${this.localize.term("environmentManager_recoveryFindings")}</strong
                                                          >
                                                        </p>
                                                        <ul>
                                                          ${repeat(
                                                            this._recoveryAssessment.findings,
                                                            (f) => `${f.code}:${f.identity ?? ""}:${f.message}`,
                                                            (f) => html`<li><code>${f.code}</code> ${f.message}</li>`,
                                                          )}
                                                        </ul>
                                                      `
                                                    : nothing}
                                                  ${this._recoveryAssessment.status === "Blocked"
                                                    ? html`<p class="error">
                                                        ${this.localize.term("environmentManager_recoveryBlocked")}
                                                      </p>`
                                                    : nothing}
                                                  ${this.#recoveryEligible(this._recoveryAssessment.status)
                                                    ? html`
                                                        <uui-button
                                                          look="secondary"
                                                          label=${this.localize.term("environmentManager_recoveryCreatePlan")}
                                                          ?disabled=${this._recovering}
                                                          @click=${() => void this.#createRecoveryPlan()}
                                                        ></uui-button>
                                                      `
                                                    : nothing}
                                                </div>
                                              `
                                            : nothing}
                                          ${this._recoveryPlan
                                            ? html`
                                                <div class="recovery-plan">
                                                  <p>
                                                    <strong>${this._recoveryPlan.status}</strong>
                                                    · ${this.localize.term("environmentManager_recoveryRisk")}:
                                                    ${this._recoveryPlan.riskLevel}
                                                    · ${this._recoveryPlan.stepCount}
                                                    ${this.localize.term("environmentManager_recoverySteps")}
                                                  </p>
                                                  <ul>
                                                    ${repeat(
                                                      this._recoveryPlan.steps ?? [],
                                                      (s) => s.id,
                                                      (s) =>
                                                        html`<li>
                                                          ${s.sequence}. ${s.operation} ${s.displayName}
                                                          ${s.blockedReason ? html` — ${s.blockedReason}` : nothing}
                                                        </li>`,
                                                    )}
                                                  </ul>
                                                  ${this._recoveryPlan.status !== "Blocked"
                                                    ? html`
                                                        <uui-button
                                                          look="secondary"
                                                          label=${this.localize.term(
                                                            "environmentManager_recoveryRequestApproval",
                                                          )}
                                                          ?disabled=${this._recovering}
                                                          @click=${() => void this.#requestRecoveryApproval()}
                                                        ></uui-button>
                                                      `
                                                    : nothing}
                                                </div>
                                              `
                                            : nothing}
                                          ${this._recoveryApproval
                                            ? html`
                                                <div class="recovery-approval">
                                                  <p>
                                                    <strong>${this._recoveryApproval.status}</strong>
                                                  </p>
                                                  ${this._recoveryApproval.status === "Pending"
                                                    ? html`
                                                        ${this._recoveryPlan?.destructive
                                                          ? html`
                                                              <label>
                                                                <input
                                                                  type="checkbox"
                                                                  .checked=${this._recoveryDestructiveAck}
                                                                  @change=${(e: Event) => {
                                                                    this._recoveryDestructiveAck = (
                                                                      e.target as HTMLInputElement
                                                                    ).checked;
                                                                  }}
                                                                />
                                                                ${this.localize.term(
                                                                  "environmentManager_recoveryDestructiveAck",
                                                                )}
                                                              </label>
                                                            `
                                                          : nothing}
                                                        ${this._recoveryPlan?.riskLevel === "Critical" ||
                                                        this._recoveryPlan?.riskLevel === "High"
                                                          ? html`
                                                              <label>
                                                                <input
                                                                  type="checkbox"
                                                                  .checked=${this._recoveryCriticalAck}
                                                                  @change=${(e: Event) => {
                                                                    this._recoveryCriticalAck = (
                                                                      e.target as HTMLInputElement
                                                                    ).checked;
                                                                  }}
                                                                />
                                                                ${this.localize.term(
                                                                  "environmentManager_recoveryCriticalAck",
                                                                )}
                                                              </label>
                                                            `
                                                          : nothing}
                                                        <uui-button
                                                          look="primary"
                                                          label=${this.localize.term("environmentManager_recoveryApprove")}
                                                          ?disabled=${this._recovering}
                                                          @click=${() => void this.#approveRecovery()}
                                                        ></uui-button>
                                                      `
                                                    : nothing}
                                                  ${this._recoveryApproval.status === "Approved"
                                                    ? html`
                                                        <label>
                                                          <input
                                                            type="checkbox"
                                                            .checked=${this._recoveryProductionConfirmed}
                                                            @change=${(e: Event) => {
                                                              this._recoveryProductionConfirmed = (
                                                                e.target as HTMLInputElement
                                                              ).checked;
                                                            }}
                                                          />
                                                          ${this.localize.term(
                                                            "environmentManager_recoveryConfirmProduction",
                                                          )}
                                                        </label>
                                                        <uui-button
                                                          look="primary"
                                                          label=${this.localize.term("environmentManager_recoveryExecute")}
                                                          ?disabled=${this._recovering}
                                                          @click=${() => void this.#executeRecovery()}
                                                        ></uui-button>
                                                      `
                                                    : nothing}
                                                </div>
                                              `
                                            : nothing}
                                          ${this._recoveryExecution
                                            ? html`
                                                <div class="recovery-execution">
                                                  <p>
                                                    <strong
                                                      >${this.#recoveryExecutionStatusLabel(
                                                        this._recoveryExecution.status,
                                                      )}</strong
                                                    >
                                                    · ${this._recoveryExecution.succeededSteps}
                                                    ${this.localize.term("environmentManager_verifyMatched")}
                                                    ${this._recoveryExecution.status === "Restored"
                                                      ? html` ·
                                                        ${this.localize.term("environmentManager_recoveryStatusVerified")}`
                                                      : nothing}
                                                  </p>
                                                  <ul>
                                                    ${repeat(
                                                      this._recoveryExecution.steps ?? [],
                                                      (s) => s.id,
                                                      (s) =>
                                                        html`<li>
                                                          ${s.sequence}. ${s.status} ${s.operation} ${s.displayName}
                                                        </li>`,
                                                    )}
                                                  </ul>
                                                  ${this._recoveryExecution.failureMessage
                                                    ? html`<p class="error">${this._recoveryExecution.failureMessage}</p>`
                                                    : nothing}
                                                </div>
                                              `
                                            : nothing}
                                        </div>
                                      `
                                    : nothing}
                                </div>
                              `
                            : nothing}
                        </div>
                      </div>
                    `}

                ${this.#activeStage !== "compare"
                  ? nothing
                  : html`
                <div class="filters">
                  <select
                    .value=${this._stateFilter}
                    @change=${(e: Event) => {
                      this._stateFilter = (e.target as HTMLSelectElement).value as StateFilter;
                      void this.#onFilterChange();
                    }}
                  >
                    <option value="">${this.localize.term("environmentManager_compareFilterAll")}</option>
                    <option value="Added">Added</option>
                    <option value="Modified">Modified</option>
                    <option value="Removed">Removed</option>
                    <option value="Conflict">Conflicts</option>
                    <option value="Unchanged">Unchanged</option>
                    <option value="Unknown">Unknown</option>
                  </select>
                  <select
                    .value=${this._kindFilter}
                    @change=${(e: Event) => {
                      this._kindFilter = (e.target as HTMLSelectElement).value;
                      void this.#onFilterChange();
                    }}
                  >
                    <option value="">${this.localize.term("environmentManager_snapshotFilterAll")}</option>
                    <option value="DocumentType">Document Types</option>
                    <option value="ElementType">Element Types</option>
                    <option value="Composition">Compositions</option>
                    <option value="DataType">Data Types</option>
                    <option value="Template">Templates</option>
                    <option value="DictionaryItem">Dictionary Items</option>
                    <option value="Language">Languages</option>
                    <option value="Domain">Domains</option>
                  </select>
                  <input
                    type="search"
                    placeholder=${this.localize.term("environmentManager_compareSearch")}
                    .value=${this._search}
                    @change=${(e: Event) => {
                      this._search = (e.target as HTMLInputElement).value;
                      void this.#onFilterChange();
                    }}
                  />
                </div>

                <div class="split">
                  <div class="groups">
                    ${this.#groupedDifferences().map(([kind, items]) => this.#renderGroup(kind, items))}
                    ${this._detail && this._detail.totalFiltered > this._detail.differences.length
                      ? html`<p class="em-meta truncated">
                          ${this.localize.term("environmentManager_compareShowingSome")}
                          ${this._detail.differences.length} / ${this._detail.totalFiltered}
                        </p>`
                      : nothing}
                  </div>

                  <aside class="detail">
                    ${this._selected ? this.#renderDetail(this._selected) : html`<p>${this.localize.term("environmentManager_compareSelectItem")}</p>`}
                  </aside>
                </div>
                `}
              </section>
            `
          : nothing}
      </section>
    `;
  }

  #renderDetail(d: ComparisonDifferenceDto) {
    const finding = this.#findingFor(d);
    const itemMissing = this._missingDependencies.filter(
      (m) => m.requiredByStableKey === d.stableKey || m.missingStableKey === d.stableKey,
    );
    const ambiguous = (this._dependencyAnalysis?.ambiguousDependencies ?? []).filter(
      (e) => e.fromStableKey === d.stableKey || e.toStableKey === d.stableKey,
    );
    const cycles = (this._dependencyAnalysis?.cycles ?? []).filter((c) => c.path.includes(d.stableKey));

    return html`
      <h3>${d.name}</h3>
      <p><span class="badge ${d.state.toLowerCase()}" aria-label=${d.state}>${this.#stateLabel(d.state)}</span> ${d.kind} · ${d.state}</p>
      <p class="meta">Match: ${d.matchConfidence}${d.logicalIdentity ? html` · Logical: ${d.logicalIdentity}` : nothing}</p>
      ${d.summary ? html`<p>${d.summary}</p>` : nothing}
      ${d.state === "Added"
        ? html`<p>${this.localize.term("environmentManager_compareAddedDetail")}</p>`
        : nothing}
      ${d.state === "Removed"
        ? html`<p>${this.localize.term("environmentManager_compareRemovedDetail")}</p>`
        : nothing}
      ${d.conflict
        ? html`
            <div class="conflict-alert" role="alert">
              <strong>${this.localize.term("environmentManager_compareConflict")}</strong>
              <p>${d.conflict.message}</p>
              <p>Code: ${d.conflict.code}</p>
              <ul>
                ${repeat(
                  d.conflict.candidateIdentities,
                  (c) => c,
                  (c) => html`<li><code>${c}</code></li>`,
                )}
              </ul>
            </div>
          `
        : nothing}
      ${d.fieldDifferences.length
        ? html`
            <table>
              <thead>
                <tr>
                  <th>Path</th>
                  <th>Change</th>
                  <th>Source</th>
                  <th>Target</th>
                </tr>
              </thead>
              <tbody>
                ${repeat(
                  d.fieldDifferences,
                  (f) => f.path,
                  (f) => html`
                    <tr>
                      <td><code>${f.path}</code></td>
                      <td>${f.changeType}</td>
                      <td><code>${f.sourceValue ?? "null"}</code></td>
                      <td><code>${f.targetValue ?? "null"}</code></td>
                    </tr>
                  `,
                )}
              </tbody>
            </table>
          `
        : nothing}

      ${finding
        ? html`
            <section class="impact-detail">
              <h4>${this.localize.term("environmentManager_impactTitle")}</h4>
              <p>
                <strong>${finding.riskLevel}</strong> · ${finding.riskScore}/100 · ${finding.changeNature}
                ${finding.blocksAutomaticPlanning
                  ? html` · <span class="blocking">${this.localize.term("environmentManager_impactBlocking")}</span>`
                  : nothing}
              </p>
              <p class="meta">
                ${this.localize.term("environmentManager_impactBlastRadius")}:
                ${finding.directDependentCount} direct · ${finding.transitiveDependentCount} transitive
              </p>
              ${finding.directDependents.length
                ? html`
                    <p><strong>${this.localize.term("environmentManager_impactDirectDependents")}</strong></p>
                    <ul>
                      ${repeat(
                        finding.directDependents,
                        (x) => x,
                        (x) => html`<li><code>${x}</code></li>`,
                      )}
                    </ul>
                  `
                : nothing}
              ${finding.transitiveDependents.length
                ? html`
                    <p><strong>${this.localize.term("environmentManager_impactTransitiveDependents")}</strong></p>
                    <ul>
                      ${repeat(
                        finding.transitiveDependents.slice(0, 20),
                        (x) => x,
                        (x) => html`<li><code>${x}</code></li>`,
                      )}
                    </ul>
                  `
                : nothing}
              ${finding.destructiveChanges.length
                ? html`
                    <div class="destructive" role="status">
                      <strong>${this.localize.term("environmentManager_impactDestructive")}</strong>
                      <ul>
                        ${repeat(
                          finding.destructiveChanges,
                          (x) => `${x.code}:${x.evidencePath ?? ""}`,
                          (x) => html`<li>${x.description}${x.evidencePath ? html` · <code>${x.evidencePath}</code>` : nothing}</li>`,
                        )}
                      </ul>
                    </div>
                  `
                : nothing}
              <p><strong>${this.localize.term("environmentManager_impactBreakdown")}</strong></p>
              <ul class="factors">
                ${repeat(
                  finding.riskFactors,
                  (f) => `${f.code}:${f.message}`,
                  (f) => html`<li>+${f.contribution} ${f.message}</li>`,
                )}
              </ul>
            </section>
          `
        : nothing}

      <section class="deps">
        <h4>${this.localize.term("environmentManager_dependenciesTitle")}</h4>
        ${this._dependencyAnalysis
          ? html`<p class="meta">
              ${this.localize.term("environmentManager_dependenciesSummary")}:
              ${this._dependencyAnalysis.summary.nodes} nodes ·
              ${this._dependencyAnalysis.summary.edges} edges ·
              ${this._dependencyAnalysis.summary.missing} missing ·
              ${this._dependencyAnalysis.summary.cycles} cycles
            </p>`
          : html`<p class="meta">${this.localize.term("environmentManager_dependenciesUnavailable")}</p>`}

        ${itemMissing.length
          ? html`
              <div class="missing" role="alert">
                <strong>${this.localize.term("environmentManager_dependenciesMissing")}</strong>
                <ul>
                  ${repeat(
                    itemMissing,
                    (m) => `${m.requiredByStableKey}:${m.missingStableKey}:${m.type}`,
                    (m) => html`
                      <li>
                        <strong>${m.missingDisplayName ?? m.missingStableKey}</strong>
                        <span class="kind">${m.type}</span>
                        <p>
                          ${this.localize.term("environmentManager_dependenciesRequiredBy")}:
                          ${m.requiredByDisplayName}
                        </p>
                        <p class="meta">
                          ${this.localize.term("environmentManager_dependenciesEvidence")}:
                          <code>${m.evidencePath}</code>
                        </p>
                        <p class="meta">${this.localize.term("environmentManager_dependenciesTargetMissing")}</p>
                      </li>
                    `,
                  )}
                </ul>
              </div>
            `
          : nothing}

        ${ambiguous.length
          ? html`
              <div class="ambiguous" role="status">
                <strong>${this.localize.term("environmentManager_dependenciesAmbiguous")}</strong>
                <ul>
                  ${repeat(
                    ambiguous,
                    (e) => `${e.fromStableKey}:${e.toStableKey}:${e.evidencePath}`,
                    (e) => html`
                      <li>
                        <code>${e.toDisplayName ?? e.toStableKey}</code>
                        <p class="meta">${e.detail ?? this.localize.term("environmentManager_dependenciesNoAutoResolve")}</p>
                      </li>
                    `,
                  )}
                </ul>
              </div>
            `
          : nothing}

        ${cycles.length
          ? html`
              <div class="cycle" role="status">
                <strong>${this.localize.term("environmentManager_dependenciesCycle")}</strong>
                <ul>
                  ${repeat(
                    cycles,
                    (c) => c.display,
                    (c) => html`<li><code>${c.display}</code></li>`,
                  )}
                </ul>
                <p class="meta">${this.localize.term("environmentManager_dependenciesCycleNote")}</p>
              </div>
            `
          : nothing}
      </section>
    `;
  }

  static override styles = css`
    /* Selects on this screen are declared locally, so they miss the shared rule in
       ui/shared-styles.ts. Keep them in step with uui-input like everywhere else. */
    select {
      font: inherit;
      color: var(--uui-color-text);
      background-color: var(--uui-color-surface);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      min-height: var(--uui-size-11, 2.5rem);
      padding: 0 2rem 0 var(--uui-size-space-3, 9px);
      appearance: none;
      background-image: linear-gradient(45deg, transparent 50%, currentColor 50%),
        linear-gradient(135deg, currentColor 50%, transparent 50%);
      background-position: right 1rem center, right 0.65rem center;
      background-size: 0.35rem 0.35rem, 0.35rem 0.35rem;
      background-repeat: no-repeat;
      cursor: pointer;
    }

    select:hover {
      border-color: var(--uui-color-border-emphasis);
    }

    select:focus-visible {
      outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
      outline-offset: 1px;
    }

    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      display: grid;
      gap: var(--uui-size-space-5);
      max-width: 72rem;
    }
    header h1 {
      margin: 0;
      font-size: var(--uui-type-h3-size);
    }
    header p {
      margin: 0.25rem 0 0;
      color: var(--uui-color-text-alt);
    }
    .readonly {
      font-weight: 600;
    }
    .selectors {
      display: grid;
      grid-template-columns: 1fr auto 1fr;
      gap: var(--uui-size-space-4);
      align-items: start;
    }

    /* A single-environment install has nothing to compare against. Showing the selectors
       anyway produced two identical dropdowns and a button that refused to work. */
    .needs-peer {
      display: grid;
      justify-items: start;
      gap: var(--uui-size-space-2);
      padding: var(--uui-size-space-5);
      border: 1px dashed var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt, transparent);
    }

    .needs-peer p {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 60ch;
    }

    /* Once the selectors are gone, the chosen pair still has to be on screen: a plan is a
       direction, and "which way round is this?" must never need a click to answer. */
    .visually-hidden {
      position: absolute;
      width: 1px;
      height: 1px;
      margin: -1px;
      padding: 0;
      overflow: hidden;
      clip: rect(0 0 0 0);
      white-space: nowrap;
      border: 0;
    }

    .context-bar {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt, transparent);
    }

    .context-pair {
      margin-right: auto;
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
    }

    .blocked-why {
      display: block;
      margin-top: var(--uui-size-space-2);
      color: var(--uui-color-text-alt);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-2);
    }
    select,
    input {
      padding: 0.5rem;
    }
    .arrow {
      padding-top: 1.75rem;
      font-size: 1.5rem;
    }
    .error {
      color: var(--uui-color-danger);
    }
    /* Five counts of the same kind read as five of the same thing. They were loose text at
       different widths, so the eye had to re-measure each one. */
    .summary {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(9rem, 1fr));
      gap: var(--uui-size-space-3);
      list-style: none;
      padding: 0;
      margin: 0;
    }

    .stat {
      display: grid;
      grid-template-columns: auto auto 1fr;
      align-items: center;
      gap: var(--uui-size-space-2);
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface, transparent);
    }

    /* A count of zero is the normal case and should not compete with one that is not. */
    .stat[data-zero] {
      color: var(--uui-color-text-alt);
      background: var(--uui-color-surface-alt, transparent);
    }

    .stat-value {
      font-size: var(--uui-type-h5-size, 1.25rem);
      font-weight: 700;
      font-variant-numeric: tabular-nums;
    }

    .stat-label {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .filters {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
    }
    /* The list is what gets read; the detail pane is empty until something is picked, and it was
       the wider of the two. */
    .split {
      display: grid;
      grid-template-columns: minmax(20rem, 1.4fr) minmax(16rem, 1fr);
      gap: var(--uui-size-space-4);
    }

    @media (max-width: 900px) {
      .split {
        grid-template-columns: 1fr;
      }
    }
    /* Forty rows of mixed types in one flat list meant finding "the document type I changed"
       by reading every line. Editors think in the backoffice's own categories. */
    .groups {
      display: grid;
      gap: var(--uui-size-space-3);
      max-height: 34rem;
      overflow: auto;
      padding-right: var(--uui-size-space-2);
    }

    .group {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface, transparent);
    }

    .group-head {
      display: grid;
      grid-template-columns: 1fr auto auto;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border-bottom: 1px solid var(--uui-color-border);
    }

    .group-pick {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      cursor: pointer;
    }

    .group-name {
      font-weight: 700;
    }

    .group-counts {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
    }

    .group-changed {
      font-size: var(--uui-type-small-size);
      font-weight: 700;
      color: var(--uui-color-warning-standalone, #ef6c00);
    }

    .group-toggle {
      all: unset;
      cursor: pointer;
      padding: 0 0.25rem;
      line-height: 1;
    }

    .group-toggle:focus-visible {
      outline: 2px solid var(--uui-color-focus, currentColor);
    }

    .truncated {
      margin: 0;
    }

    .diff-list {
      list-style: none;
      margin: 0;
      padding: var(--uui-size-space-2);
      display: grid;
      gap: 0.15rem;
    }

    .diff-list li {
      display: grid;
      grid-template-columns: auto 1fr;
      align-items: center;
      gap: var(--uui-size-space-2);
    }
    /* Every row carried the same full border, so a list of forty looked like one grey block and
       the state of each item — the thing being read — was a 1.25rem box lost among them. */
    .diff-list button {
      width: 100%;
      text-align: left;
      display: grid;
      grid-template-columns: auto auto auto 1fr;
      gap: 0.5rem;
      align-items: center;
      padding: 0.4rem 0.6rem;
      border: 1px solid transparent;
      border-left: 3px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: transparent;
      cursor: pointer;
    }

    .diff-list button:hover {
      background: var(--uui-color-surface-alt, transparent);
    }

    .diff-list li:has(.badge.added) button {
      border-left-color: #2e7d32;
    }

    .diff-list li:has(.badge.modified) button {
      border-left-color: #ef6c00;
    }

    .diff-list li:has(.badge.removed) button {
      border-left-color: #c62828;
    }

    .diff-list li:has(.badge.conflict) button {
      border-left-color: #6a1b9a;
    }
    .risk {
      font-size: 0.75rem;
      font-weight: 700;
      text-transform: uppercase;
    }
    .risk.critical,
    .risk.high {
      color: #c62828;
    }
    .risk.medium {
      color: #ef6c00;
    }
    .impact-summary ul {
      display: flex;
      flex-wrap: wrap;
      gap: 1rem;
      list-style: none;
      padding: 0;
      margin: 0.5rem 0 0;
    }
    .impact-detail .blocking {
      color: #c62828;
      font-weight: 700;
    }
    .destructive {
      border: 2px solid #c62828;
      padding: var(--uui-size-space-3);
    }
    .factors {
      margin: 0;
      padding-left: 1.25rem;
    }
    .diff-list button.active {
      outline: 2px solid var(--uui-color-focus);
    }
    .badge {
      display: inline-flex;
      width: 1.25rem;
      height: 1.25rem;
      align-items: center;
      justify-content: center;
      border: 1px solid var(--uui-color-border);
      font-weight: 700;
    }
    .badge.added {
      border-color: #2e7d32;
    }
    .badge.removed {
      border-color: #c62828;
    }
    .badge.modified {
      border-color: #ef6c00;
    }
    .badge.conflict {
      border-color: #6a1b9a;
      font-weight: 800;
    }
    .kind {
      color: var(--uui-color-text-alt);
      font-size: 0.85em;
    }
    .detail {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-4);
      max-height: 32rem;
      overflow: auto;
    }

    /* Nothing selected is the state this panel is in most of the time, and it was a tall empty
       box with one line of text pinned to the top corner. */
    .detail:has(> p:only-child) {
      display: grid;
      place-items: center;
      text-align: center;
      color: var(--uui-color-text-alt);
      background: var(--uui-color-surface-alt, transparent);
      border-style: dashed;
      min-height: 12rem;
    }
    .conflict-alert {
      border: 2px solid #6a1b9a;
      padding: var(--uui-size-space-3);
      margin: var(--uui-size-space-3) 0;
    }
    .deps {
      margin-top: var(--uui-size-space-4);
      display: grid;
      gap: var(--uui-size-space-3);
    }
    .deps h4 {
      margin: 0;
    }
    .missing {
      border: 2px solid #c62828;
      padding: var(--uui-size-space-3);
    }
    .ambiguous {
      border: 2px solid #ef6c00;
      padding: var(--uui-size-space-3);
    }
    .cycle {
      border: 2px solid #6a1b9a;
      padding: var(--uui-size-space-3);
    }
    .missing ul,
    .ambiguous ul,
    .cycle ul {
      margin: 0.5rem 0 0;
      padding-left: 1.25rem;
    }
    table {
      width: 100%;
      border-collapse: collapse;
      font-size: 0.9rem;
    }
    th,
    td {
      border-top: 1px solid var(--uui-color-border);
      padding: 0.35rem;
      text-align: left;
      vertical-align: top;
    }
    code {
      word-break: break-word;
    }
    @media (max-width: 900px) {
      .selectors,
      .split {
        grid-template-columns: 1fr;
      }
      .arrow {
        padding-top: 0;
      }
    }
  `;
}

export default UmbfyEnvironmentManagerCompareElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-compare": UmbfyEnvironmentManagerCompareElement;
  }
}
