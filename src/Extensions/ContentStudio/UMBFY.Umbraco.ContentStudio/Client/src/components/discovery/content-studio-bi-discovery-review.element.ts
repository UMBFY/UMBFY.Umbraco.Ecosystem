import { customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  isBulkAcceptEligibleSuggestion,
  type BusinessDiscoveryProposalSummaryView,
  type BusinessDiscoveryProposalView,
} from "../../api/content-studio-business-discovery.api.js";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import type { ContentStudioEntityLabel } from "../../api/content-studio-entity-labels.js";
import type { DiscoveryLocalDecision } from "./discovery-types.js";
import {
  discoveryDocumentKindLabel,
  discoveryEvidenceLabel,
  discoveryFieldLabel,
  discoveryOperationLabel,
  discoveryProposalStateLabel,
  discoveryReviewStatusLabel,
  evidenceBadgeColor,
  formatDiscoveryValue,
  sourceLabelForIds,
} from "./discovery-display.helpers.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";

@customElement("umbfy-content-studio-bi-discovery-review")
export class ContentStudioBiDiscoveryReviewElement extends UmbLitElement {
  @property({ attribute: false }) proposals: BusinessDiscoveryProposalSummaryView[] = [];
  @property({ attribute: false }) proposal?: BusinessDiscoveryProposalView;
  @property({ attribute: false }) sources: KnowledgeSourceView[] = [];
  @property({ attribute: false }) documentLabels: Record<string, ContentStudioEntityLabel> = {};
  @property({ attribute: false }) localDecisions: Record<string, DiscoveryLocalDecision> = {};
  @property({ type: Boolean }) canDecide = false;
  @property({ type: Boolean }) busy = false;
  @property({ type: Boolean }) readonly = false;

  #fire(name: string, detail?: unknown): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true, composed: true }));
  }

  #effectiveReviewStatus(itemId: string, serverStatus: string): string {
    const local = this.localDecisions[itemId];
    if (!local) return serverStatus;
    if (local.decision === "accept") return "Accepted";
    if (local.decision === "reject") return "Rejected";
    return "Edited";
  }

  #bulkEligibleCount(): number {
    const proposal = this.proposal;
    if (!proposal) return 0;
    return proposal.suggestions.filter((s) => isBulkAcceptEligibleSuggestion(s) && !this.localDecisions[s.id]).length;
  }

  override render() {
    const proposal = this.proposal;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biDiscoveryReview")}>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryReviewHint")}</p>
        ${this.proposals.length
          ? html`<section>
              <h3>${this.localize.term("contentStudio_biDiscoveryRecentProposals")}</h3>
              <ul class="meta-list">
                ${this.proposals.map(
                  (p) => html`<li class="row">
                    <span>
                      <strong>${discoveryProposalStateLabel((t) => this.localize.term(t), p.state)}</strong>
                      <span class="meta">
                        · ${p.itemCount} ${this.localize.term("contentStudio_biDiscoverySuggestions")}
                        · ${p.culture || this.localize.term("contentStudio_biInherited")}
                      </span>
                    </span>
                    <uui-button look="secondary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-load-proposal", { proposalId: p.id })}
                      >${this.localize.term("contentStudio_biDiscoveryOpenProposal")}</uui-button
                    >
                  </li>`,
                )}
              </ul>
            </section>`
          : html`<p class="empty" role="status">${this.localize.term("contentStudio_biDiscoveryNoProposals")}</p>`}

        ${!proposal
          ? nothing
          : html`<section>
              <p class="meta">
                ${this.localize.term("contentStudio_biStatus")}:
                <strong>${discoveryProposalStateLabel((t) => this.localize.term(t), proposal.state)}</strong>
                · ${this.localize.term("contentStudio_biDiscoverySuggestions")}: <strong>${proposal.suggestions.length}</strong>
                · ${this.localize.term("contentStudio_biDiscoveryApplyTarget")}:
                <strong
                  >${proposal.applyTarget === "culture"
                    ? `${this.localize.term("contentStudio_biDiscoveryApplyTargetCulture")}${proposal.applyTargetCulture ? ` (${proposal.applyTargetCulture})` : ""}`
                    : this.localize.term("contentStudio_biDiscoveryApplyTargetGlobal")}</strong
                >
              </p>
              ${this.canDecide && !this.readonly
                ? html`<div class="actions">
                    <uui-button
                      look="secondary"
                      .disabled=${this.busy || this.#bulkEligibleCount() === 0}
                      @click=${() => this.#fire("umbfy-bi-discovery-bulk-accept")}
                      >${this.localize.term("contentStudio_biDiscoveryBulkAccept")}</uui-button
                    >
                    <uui-button look="primary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-save-decisions")}
                      >${this.localize.term("contentStudio_biDiscoverySaveDecisions")}</uui-button
                    >
                    <uui-button look="primary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-apply")}
                      >${this.localize.term("contentStudio_biDiscoveryApplyAccepted")}</uui-button
                    >
                  </div>`
                : nothing}
              ${!proposal.suggestions.length
                ? html`<p class="empty">${this.localize.term("contentStudio_biDiscoveryNoSuggestions")}</p>`
                : html`<table class="table">
                    <thead>
                      <tr>
                        <th>${this.localize.term("contentStudio_biDiscoveryField")}</th>
                        <th>${this.localize.term("contentStudio_biDiscoveryChange")}</th>
                        <th>${this.localize.term("contentStudio_biDiscoveryEvidence")}</th>
                        <th>${this.localize.term("contentStudio_biStatus")}</th>
                        ${this.canDecide && !this.readonly ? html`<th>${this.localize.term("contentStudio_biDiscoveryActions")}</th>` : nothing}
                      </tr>
                    </thead>
                    <tbody>
                      ${proposal.suggestions.map((s) => this.#renderSuggestionRow(s))}
                    </tbody>
                  </table>`}
            </section>`}
      </uui-box>
    `;
  }

  #renderSuggestionRow(s: BusinessDiscoveryProposalView["suggestions"][number]) {
    const status = this.#effectiveReviewStatus(s.id, s.reviewStatus);
    const local = this.localDecisions[s.id];
    const displayValue =
      local?.decision === "edit" && local.editedValue !== undefined
        ? local.editedValue
        : s.proposedValue;
    const empty = this.localize.term("contentStudio_biDiscoveryEmptyValue");
    return html`<tr>
      <td>
        <strong>${discoveryFieldLabel((t) => this.localize.term(t), s.fieldPath)}</strong>
        <p class="meta">
          ${discoveryDocumentKindLabel((t) => this.localize.term(t), s.documentKind)} ·
          ${discoveryOperationLabel((t) => this.localize.term(t), s.operationType)}
        </p>
      </td>
      <td>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryCurrent")}</p>
        <p>${formatDiscoveryValue(s.currentValue, empty)}</p>
        <p class="meta">${this.localize.term("contentStudio_biDiscoveryProposed")}</p>
        <p>${formatDiscoveryValue(displayValue ?? null, empty)}</p>
        ${s.reason ? html`<p class="meta">${s.reason}</p>` : nothing}
      </td>
      <td>
        <div class="badge-row">
          <uui-tag look="secondary" color=${evidenceBadgeColor(s.evidenceClass)}
            >${discoveryEvidenceLabel((t) => this.localize.term(t), s.evidenceClass)}</uui-tag
          >
        </div>
        <p class="meta">${sourceLabelForIds((t) => this.localize.term(t), this.documentLabels, this.sources, s.sourceIds)}</p>
      </td>
      <td>${discoveryReviewStatusLabel((t) => this.localize.term(t), status)}</td>
      ${this.canDecide && !this.readonly
        ? html`<td>
            <div class="actions">
              <uui-button look="secondary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-decision", { itemId: s.id, decision: "accept" })}
                >${this.localize.term("contentStudio_biDiscoveryAccept")}</uui-button
              >
              <uui-button look="secondary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-decision", { itemId: s.id, decision: "reject" })}
                >${this.localize.term("contentStudio_biDiscoveryReject")}</uui-button
              >
            </div>
            <uui-textarea
              label=${this.localize.term("contentStudio_biDiscoveryEditValue")}
              .value=${local?.editedValue ?? s.proposedValue ?? ""}
              @input=${(e: Event) =>
                this.#fire("umbfy-bi-discovery-edit-value", {
                  itemId: s.id,
                  value: (e.target as HTMLTextAreaElement).value,
                })}
            ></uui-textarea>
            <uui-button look="secondary" .disabled=${this.busy} @click=${() => this.#fire("umbfy-bi-discovery-decision", { itemId: s.id, decision: "edit" })}
              >${this.localize.term("contentStudio_biDiscoveryMarkEdited")}</uui-button
            >
          </td>`
        : nothing}
    </tr>`;
  }

  static override styles = [discoverySharedStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery-review": ContentStudioBiDiscoveryReviewElement;
  }
}