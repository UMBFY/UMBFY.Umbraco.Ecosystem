import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type {
  BusinessDiscoveryItemDecision,
  BusinessDiscoveryProposalView,
  BusinessDiscoverySuggestionView,
} from "../../api/content-studio-business-discovery.api.js";
import { profileField } from "../business/business-profile-steps.js";
import { chosenFromStart, notFound, openSuggestions, readableValue, storedValue } from "./suggestion-values.js";

/**
 * What AI suggests for the business profile: a card per field with the text of today, the new text that can be changed,
 * and where it comes from. One button adds everything that is chosen.
 */
@customElement("umbfy-content-studio-profile-suggestions")
export class ContentStudioProfileSuggestionsElement extends UmbLitElement {
  @property({ attribute: false }) proposal?: BusinessDiscoveryProposalView;
  /** Names of the pages by knowledge source, to say where a suggestion was found. */
  @property({ attribute: false }) sourceNames: Record<string, string> = {};
  @property({ type: Boolean }) busy = false;
  @state() private _chosen = new Set<string>();
  @state() private _texts: Record<string, string> = {};

  override willUpdate(changed: Map<string, unknown>): void {
    const before = changed.get("proposal") as BusinessDiscoveryProposalView | undefined;
    if (!changed.has("proposal") || !this.proposal || before?.id === this.proposal.id) return;
    this._texts = {};
    this._chosen = new Set(this.#open.filter(chosenFromStart).map((s) => s.id));
  }

  get #open(): BusinessDiscoverySuggestionView[] {
    return openSuggestions(this.proposal?.suggestions ?? []).flatMap((g) => g.suggestions);
  }

  #term(key: string, ...values: (string | number)[]): string {
    return this.localize.term(`contentStudio_${key}`, ...values);
  }

  #fieldName(path: string): string {
    const field = profileField(path);
    return field ? this.#term(field.label) : path;
  }

  #choose(id: string, use: boolean): void {
    const next = new Set(this._chosen);
    if (use) next.add(id);
    else next.delete(id);
    this._chosen = next;
  }

  #add(): void {
    // Something accepted in an earlier visit is added with the rest, unless it is taken back here.
    const decisions = this.#open
      .filter((s) => this._chosen.has(s.id) || s.reviewStatus !== "Pending")
      .map((s): BusinessDiscoveryItemDecision => {
        if (!this._chosen.has(s.id)) return { itemId: s.id, decision: "reject" };
        const text = this._texts[s.id];
        return text === undefined || text === readableValue(s.proposedValue)
          ? { itemId: s.id, decision: "accept" }
          : { itemId: s.id, decision: "edit", editedValue: storedValue(s.fieldPath, text) };
      });
    this.#send("profile-suggestions-add", decisions);
  }

  #dismiss(): void {
    const all = (this.proposal?.suggestions ?? []).filter((s) => ["Pending", "Accepted", "Edited"].includes(s.reviewStatus));
    this.#send(
      "profile-suggestions-dismiss",
      all.map((s) => ({ itemId: s.id, decision: "reject" })),
    );
  }

  #send(name: string, decisions: BusinessDiscoveryItemDecision[]): void {
    this.dispatchEvent(new CustomEvent(name, { detail: { decisions } }));
  }

  override render() {
    const proposal = this.proposal;
    if (!proposal) return nothing;
    const groups = openSuggestions(proposal.suggestions);
    const missing = notFound(proposal.suggestions);
    const failed = proposal.suggestions.filter((s) => s.reviewStatus === "Failed" || s.reviewStatus === "Conflict");
    // A text box that was emptied has nothing to add.
    const count = this.#open.filter((s) => this._chosen.has(s.id) && this._texts[s.id]?.trim() !== "").length;
    const complete = count === this.#open.filter((s) => this._chosen.has(s.id)).length;
    return html`<uui-box headline=${this.#term("bpSuggestionsTitle")} data-testid="cs-profile-suggestions">
      ${groups.length
        ? html`<p>${this.#term(proposal.canDecide ? "bpSuggestionsIntro" : "bpSuggestionsClosed")}</p>`
        : html`<p>${this.#term("bpSuggestionsNone")}</p>`}
      ${proposal.applyTarget === "culture" && proposal.applyTargetCulture
        ? html`<p class="muted">${this.#term("bpSuggestionsLanguage", proposal.applyTargetCulture)}</p>`
        : nothing}
      ${groups.map(
        (group) => html`<section>
          <h3>${this.#term(group.step.title)}</h3>
          ${group.suggestions.map((s) => this.#renderSuggestion(s, proposal.canDecide))}
        </section>`,
      )}
      ${missing.length
        ? html`<p class="muted">${this.#term("bpSuggestionsMissing", missing.map((p) => this.#fieldName(p)).join(", "))}</p>`
        : nothing}
      ${failed.length
        ? html`<p class="problem" role="alert">${this.#term("bpSuggestionsFailed", failed.map((s) => this.#fieldName(s.fieldPath)).join(", "))}</p>`
        : nothing}
      ${groups.length && proposal.canDecide
        ? html`<div class="actions">
            <uui-button look="secondary" label=${this.#term("bpSuggestionsDismiss")} ?disabled=${this.busy} @click=${() => this.#dismiss()}></uui-button>
            <uui-button
              look="primary"
              color="positive"
              data-testid="cs-profile-suggestions-add"
              label=${count ? this.#term("bpSuggestionsAdd", count) : this.#term("bpSuggestionsChoose")}
              ?disabled=${this.busy || !count || !complete}
              .state=${this.busy ? "waiting" : undefined}
              @click=${() => this.#add()}
            ></uui-button>
          </div>`
        : nothing}
    </uui-box>`;
  }

  #renderSuggestion(s: BusinessDiscoverySuggestionView, canDecide: boolean) {
    const now = readableValue(s.currentValue);
    const suggested = this._texts[s.id] ?? readableValue(s.proposedValue);
    const name = this.#fieldName(s.fieldPath);
    const pages = [...new Set(s.sourceIds.map((id) => this.sourceNames[id]).filter(Boolean))];
    const guess = s.evidenceClass !== "SourceSupported";
    const chosen = this._chosen.has(s.id);
    return html`<article class=${chosen ? "chosen" : ""}>
      <div class="head">
        ${canDecide
          ? html`<uui-checkbox
              label=${name}
              .checked=${chosen}
              ?disabled=${this.busy}
              @change=${(e: Event) => this.#choose(s.id, (e.target as HTMLInputElement).checked)}
              ><strong>${name}</strong></uui-checkbox
            >`
          : html`<strong>${name}</strong>`}
        <span class="origin ${guess ? "guess" : ""}"
          >${s.evidenceClass === "ConflictingEvidence"
            ? this.#term("bpOriginConflict")
            : guess
              ? this.#term("bpOriginGuess")
              : pages.length
                ? this.#term("bpOriginPages", pages.slice(0, 3).join(", "))
                : this.#term("bpOriginWebsite")}</span
        >
      </div>
      ${now
        ? html`<div class="now">
            <span class="muted">${this.#term(s.operationType === "append" ? "bpNowKeep" : "bpNowReplace")}</span>
            <p>${now}</p>
          </div>`
        : nothing}
      ${canDecide
        ? html`<uui-textarea
            label=${this.#term("bpSuggestedText", name)}
            auto-height
            rows="1"
            .value=${suggested}
            ?readonly=${this.busy}
            @input=${(e: Event) => {
              this._texts = { ...this._texts, [s.id]: (e.target as HTMLTextAreaElement).value };
              this.#choose(s.id, true);
            }}
          ></uui-textarea>`
        : html`<p class="text">${suggested}</p>`}
      ${guess && s.reason ? html`<p class="muted">${s.reason}</p>` : nothing}
    </article>`;
  }

  static override styles = css`
    :host {
      display: block;
    }

    section {
      margin-top: var(--uui-size-space-5);
    }

    h3 {
      margin: 0 0 var(--uui-size-space-3);
      font-size: var(--uui-type-h5-size);
    }

    article {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
      margin-bottom: var(--uui-size-space-3);
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-left-width: 4px;
      border-radius: var(--uui-border-radius);
    }

    article.chosen {
      border-left-color: var(--uui-color-positive);
    }

    .head {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-2) var(--uui-size-space-4);
    }

    .origin,
    .muted {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .origin.guess {
      color: var(--uui-color-warning-standalone, #a17700);
      font-weight: 600;
    }

    .now p,
    .text {
      margin: 0;
      white-space: pre-line;
    }

    .now p {
      padding-left: var(--uui-size-space-3);
      border-left: 2px solid var(--uui-color-border);
      color: var(--uui-color-text-alt);
    }

    article p.muted {
      margin: 0;
    }

    uui-textarea {
      width: 100%;
    }

    .problem {
      color: var(--uui-color-danger);
    }

    .actions {
      position: sticky;
      bottom: 0;
      display: flex;
      flex-wrap: wrap;
      justify-content: flex-end;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-4);
      padding: var(--uui-size-space-3) 0;
      background: var(--uui-color-surface);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-profile-suggestions": ContentStudioProfileSuggestionsElement;
  }
}
