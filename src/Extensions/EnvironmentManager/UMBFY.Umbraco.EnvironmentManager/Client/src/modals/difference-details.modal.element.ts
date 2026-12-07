import { css, html, nothing, customElement, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type {
  DifferenceDetailsModalData,
  DifferenceDetailsModalValue,
} from "./difference-details.modal.token.js";

/** The one-character mark for a state, matching the badges in the list behind the sidebar. */
function stateLabel(state: string): string {
  switch (state) {
    case "Added":
      return "+";
    case "Modified":
      return "~";
    case "Removed":
      return "\u2212";
    case "Conflict":
      return "!";
    case "Unchanged":
      return "=";
    default:
      return "?";
  }
}

@customElement("umbfy-em-difference-details-modal")
export class UmbfyEmDifferenceDetailsModalElement extends UmbModalBaseElement<
  DifferenceDetailsModalData,
  DifferenceDetailsModalValue
> {
  override render() {
    const d = this.data?.difference;
    if (!d) return nothing;
    const finding = this.data?.finding;
    const itemMissing = this.data?.missing ?? [];
    const ambiguous = this.data?.ambiguous ?? [];
    const cycles = this.data?.cycles ?? [];

    return html`
      <umb-body-layout headline=${d.name}>
        <uui-box>

      <p><span class="badge ${d.state.toLowerCase()}" aria-label=${d.state}>${stateLabel(d.state)}</span> ${d.kind} · ${d.state}</p>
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
        </uui-box>
        <uui-button
          slot="actions"
          look="secondary"
          label="Close"
          @click=${() => {
            this.modalContext?.setValue({ closed: true });
            this.modalContext?.submit();
          }}
        ></uui-button>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .meta {
      color: var(--uui-color-text-alt);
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
    }

    .conflict-alert {
      border: 2px solid #6a1b9a;
      padding: var(--uui-size-space-3);
    }

    table {
      width: 100%;
      border-collapse: collapse;
      font-size: var(--uui-type-small-size);
    }

    th,
    td {
      text-align: left;
      padding: 0.3rem 0.4rem;
      border-bottom: 1px solid var(--uui-color-border);
      vertical-align: top;
    }

    code {
      word-break: break-all;
    }

    .blocking {
      color: var(--uui-color-danger);
      font-weight: 700;
    }

    .impact-detail,
    .deps {
      margin-top: var(--uui-size-space-4);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-difference-details-modal": UmbfyEmDifferenceDetailsModalElement;
  }
}

export default UmbfyEmDifferenceDetailsModalElement;
