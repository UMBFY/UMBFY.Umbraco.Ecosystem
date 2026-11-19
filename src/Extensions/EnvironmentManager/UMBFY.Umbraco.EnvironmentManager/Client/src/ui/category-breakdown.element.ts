import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ComparisonKindSummaryDto } from "../api/comparisons.api.js";

type Category = {
  /** Server-side SnapshotItemKind name. */
  kind: string;
  label: string;
  /** False for kinds this version never promotes, so their absence is explained rather than silent. */
  promoted: boolean;
};

/**
 * Schema kinds first, in the order a person thinks about them, then the two kinds V1 does not
 * promote. Content and media exist in the snapshot model, so leaving them out entirely reads as
 * "something is missing" rather than "this is out of scope".
 */
export const CATEGORIES: readonly Category[] = [
  { kind: "DocumentType", label: "Document types", promoted: true },
  { kind: "ElementType", label: "Element types", promoted: true },
  { kind: "Composition", label: "Compositions", promoted: true },
  { kind: "DataType", label: "Data types", promoted: true },
  { kind: "Template", label: "Templates", promoted: true },
  { kind: "DictionaryItem", label: "Dictionary items", promoted: true },
  { kind: "Language", label: "Languages", promoted: true },
  { kind: "Domain", label: "Domains", promoted: true },
  { kind: "Content", label: "Content", promoted: false },
  { kind: "Media", label: "Media", promoted: false },
];

const EMPTY: ComparisonKindSummaryDto = {
  total: 0,
  unchanged: 0,
  added: 0,
  modified: 0,
  removed: 0,
  conflict: 0,
  unknown: 0,
};

/** Changed = everything the promotion would touch. */
export function changedCount(summary: ComparisonKindSummaryDto): number {
  return summary.added + summary.modified + summary.removed + summary.conflict;
}

/**
 * Per-category breakdown of a comparison: what differs, of which kind, and in which direction.
 * The server already returns `byKind`; nothing rendered it before, so the only answer a person
 * got was a single total.
 */
@customElement("umbfy-em-category-breakdown")
export class UmbfyEmCategoryBreakdownElement extends UmbLitElement {
  @property({ type: Object })
  byKind?: Record<string, ComparisonKindSummaryDto>;

  /** Hide categories with nothing in them, for a compact summary. */
  @property({ type: Boolean, attribute: "changed-only" })
  changedOnly = false;

  #summaryFor(kind: string): ComparisonKindSummaryDto {
    return this.byKind?.[kind] ?? EMPTY;
  }

  override render() {
    if (!this.byKind) {
      return nothing;
    }

    const rows = CATEGORIES.map((category) => ({
      category,
      summary: this.#summaryFor(category.kind),
    })).filter(({ category, summary }) => {
      if (!this.changedOnly) {
        return true;
      }

      return changedCount(summary) > 0 || !category.promoted;
    });

    const totalChanged = rows.reduce((sum, r) => sum + changedCount(r.summary), 0);
    // Scale every bar against the busiest category, so bar length compares like with like.
    // Scaling each bar to its own category's total made "1 of 1 document type" look like more
    // work than "1 of 20 data types".
    const busiest = Math.max(1, ...rows.map((r) => changedCount(r.summary)));

    return html`
      <div class="head">
        <strong>By category</strong>
        <span class="em-meta">${totalChanged} item${totalChanged === 1 ? "" : "s"} to promote</span>
      </div>
      <ul>
        ${rows.map(({ category, summary }) => this.#renderRow(category, summary, busiest))}
      </ul>
      <p class="note">
        Schema only. Content and media are not transferred by this version — move those with your
        normal content workflow.
      </p>
    `;
  }

  #renderRow(category: Category, summary: ComparisonKindSummaryDto, busiest: number) {
    const changed = changedCount(summary);

    if (!category.promoted) {
      return html`
        <li class="row row--excluded" data-kind=${category.kind}>
          <span class="label">${category.label}</span>
          <span class="bar bar--excluded" aria-hidden="true"></span>
          <span class="counts em-meta">Not transferred in this version</span>
        </li>
      `;
    }

    const pct = (n: number) => `${(n / busiest) * 100}%`;

    return html`
      <li class="row" data-kind=${category.kind}>
        <span class="label">${category.label}</span>
        <span
          class="bar"
          role="img"
          aria-label=${`${category.label}: ${summary.added} added, ${summary.modified} changed, ${summary.removed} removed, ${summary.unchanged} unchanged`}
        >
          <span class="seg seg--added" style=${`width:${pct(summary.added)}`}></span>
          <span class="seg seg--modified" style=${`width:${pct(summary.modified)}`}></span>
          <span class="seg seg--removed" style=${`width:${pct(summary.removed)}`}></span>
          <span class="seg seg--conflict" style=${`width:${pct(summary.conflict)}`}></span>
        </span>
        <span class="counts">
          ${changed === 0
            ? html`<em class="em-meta">No changes${summary.total ? ` · ${summary.total} in step` : ""}</em>`
            : html`
                ${summary.added ? html`<span class="tag tag--added">${summary.added} new</span>` : nothing}
                ${summary.modified ? html`<span class="tag tag--modified">${summary.modified} changed</span>` : nothing}
                ${summary.removed ? html`<span class="tag tag--removed">${summary.removed} removed</span>` : nothing}
                ${summary.conflict ? html`<span class="tag tag--conflict">${summary.conflict} conflict</span>` : nothing}
                <span class="em-meta">of ${summary.total}</span>
              `}
        </span>
      </li>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }

    .head {
      display: flex;
      align-items: baseline;
      gap: var(--uui-size-space-3);
      margin-bottom: var(--uui-size-space-3);
    }

    .em-meta {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-2);
    }

    .row {
      display: grid;
      grid-template-columns: minmax(8rem, 10rem) minmax(4rem, 1fr) minmax(10rem, auto);
      align-items: center;
      gap: var(--uui-size-space-3);
    }

    .row--excluded .label,
    .row--excluded .counts {
      color: var(--uui-color-text-alt);
    }

    .label {
      font-weight: 600;
    }

    .bar {
      display: flex;
      height: 0.5rem;
      border-radius: 999px;
      overflow: hidden;
      background: var(--uui-color-surface-alt, #eee);
      border: 1px solid var(--uui-color-border);
    }

    .bar--excluded {
      background: repeating-linear-gradient(
        45deg,
        var(--uui-color-surface-alt, #eee),
        var(--uui-color-surface-alt, #eee) 4px,
        transparent 4px,
        transparent 8px
      );
    }

    .seg {
      display: block;
      height: 100%;
    }

    .seg--added {
      background: var(--uui-color-positive, #2f9e44);
    }

    .seg--modified {
      background: var(--uui-color-warning, #e8a33d);
    }

    .seg--removed {
      background: var(--uui-color-danger, #d42054);
    }

    .seg--conflict {
      background: var(--uui-color-danger-emphasis, #a11043);
    }

    .counts {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-1);
      justify-content: flex-end;
    }

    .tag {
      font-size: var(--uui-type-small-size);
      border-radius: var(--uui-border-radius);
      padding: 0 0.4rem;
      border: 1px solid currentColor;
      white-space: nowrap;
    }

    .tag--added {
      color: var(--uui-color-positive, #2f9e44);
    }

    .tag--modified {
      color: var(--uui-color-warning-standalone, #9a6700);
    }

    .tag--removed,
    .tag--conflict {
      color: var(--uui-color-danger, #d42054);
    }

    .note {
      margin: var(--uui-size-space-4) 0 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    @media (max-width: 767px) {
      .row {
        grid-template-columns: 1fr;
        gap: var(--uui-size-space-1);
      }

      .counts {
        justify-content: flex-start;
      }
    }
  `;
}

export default UmbfyEmCategoryBreakdownElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-category-breakdown": UmbfyEmCategoryBreakdownElement;
  }
}
