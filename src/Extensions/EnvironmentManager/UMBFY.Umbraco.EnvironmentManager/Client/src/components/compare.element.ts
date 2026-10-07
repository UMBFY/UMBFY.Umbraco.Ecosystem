import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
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
    await this.#refreshFreshness();
  }

  async #onTargetChange(e: Event): Promise<void> {
    this._targetId = (e.target as HTMLSelectElement).value;
    this._summary = null;
    this._detail = null;
    this._selected = null;
    this._dependencyAnalysis = null;
    this._missingDependencies = [];
    await this.#refreshFreshness();
  }

  async #compare(): Promise<void> {
    if (!this._sourceId || !this._targetId || this._sourceId === this._targetId) {
      this._error = this.localize.term("environmentManager_compareSameEnvironment");
      return;
    }
    this._comparing = true;
    this._error = "";
    this._selected = null;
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
    } catch (err) {
      this._error = err instanceof Error ? err.message : this.localize.term("environmentManager_compareFailed");
      this._summary = null;
      this._detail = null;
      this._dependencyAnalysis = null;
      this._missingDependencies = [];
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

  override render() {
    if (this._loading) {
      return html`<p>${this.localize.term("environmentManager_compareLoading")}</p>`;
    }

    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_compareTitle")}</h1>
          <p>${this.localize.term("environmentManager_compareSubtitle")}</p>
          <p class="readonly">${this.localize.term("environmentManager_compareReadOnly")}</p>
        </header>

        <div class="selectors">
          <label>
            <span>${this.localize.term("environmentManager_compareSource")}</span>
            <select .value=${this._sourceId} @change=${this.#onSourceChange}>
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
            ?disabled=${this._comparing || !this._sourceId || !this._targetId}
            @click=${() => void this.#compare()}
          ></uui-button>
        </div>

        ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}

        ${this._summary
          ? html`
              <section class="results" aria-live="polite">
                <h2>
                  ${this.#envName(this._summary.sourceEnvironmentId)} → ${this.#envName(this._summary.targetEnvironmentId)}
                </h2>
                <ul class="summary" aria-label=${this.localize.term("environmentManager_compareSummary")}>
                  <li><span class="badge added" aria-label="Added">+</span> Added ${this._summary.added}</li>
                  <li><span class="badge modified" aria-label="Modified">~</span> Modified ${this._summary.modified}</li>
                  <li><span class="badge removed" aria-label="Removed">−</span> Removed ${this._summary.removed}</li>
                  <li><span class="badge conflict" aria-label="Conflict">!</span> Conflicts ${this._summary.conflict}</li>
                  <li><span class="badge unchanged" aria-label="Unchanged">=</span> Unchanged ${this._summary.unchanged}</li>
                </ul>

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
                  <ul class="diff-list">
                    ${repeat(
                      this._detail?.differences ?? [],
                      (d) => `${d.kind}:${d.stableKey}`,
                      (d) => html`
                        <li>
                          <button
                            type="button"
                            class=${this._selected?.stableKey === d.stableKey && this._selected?.kind === d.kind ? "active" : ""}
                            @click=${() => {
                              this._selected = d;
                            }}
                          >
                            <span class="badge ${d.state.toLowerCase()}" aria-label=${d.state}>${this.#stateLabel(d.state)}</span>
                            <span class="kind">${d.kind}</span>
                            <strong>${d.name}</strong>
                          </button>
                        </li>
                      `,
                    )}
                  </ul>

                  <aside class="detail">
                    ${this._selected ? this.#renderDetail(this._selected) : html`<p>${this.localize.term("environmentManager_compareSelectItem")}</p>`}
                  </aside>
                </div>
              </section>
            `
          : nothing}
      </section>
    `;
  }

  #renderDetail(d: ComparisonDifferenceDto) {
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
            <div class="conflict" role="alert">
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
    .summary {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      list-style: none;
      padding: 0;
      margin: 0;
    }
    .filters {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
    }
    .split {
      display: grid;
      grid-template-columns: minmax(16rem, 1fr) minmax(18rem, 1.2fr);
      gap: var(--uui-size-space-4);
    }
    .diff-list {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: 0.25rem;
      max-height: 32rem;
      overflow: auto;
    }
    .diff-list button {
      width: 100%;
      text-align: left;
      display: grid;
      grid-template-columns: auto auto 1fr;
      gap: 0.5rem;
      align-items: center;
      padding: 0.5rem;
      border: 1px solid var(--uui-color-border);
      background: transparent;
      cursor: pointer;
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
      padding: var(--uui-size-space-4);
      max-height: 32rem;
      overflow: auto;
    }
    .conflict {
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
