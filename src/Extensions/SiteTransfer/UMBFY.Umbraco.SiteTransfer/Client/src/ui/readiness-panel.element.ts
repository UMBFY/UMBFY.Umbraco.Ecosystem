import { css, html, nothing, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  byActionPriority,
  groupByCategory,
  READINESS_DOCS_ROOT,
  type ReadinessCheckDto,
  type ReadinessReportDto,
  type ReadinessStatus,
} from "../api/readiness.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";

const STATUS_LABEL: Record<ReadinessStatus, string> = {
  Pass: "OK",
  Warn: "Review",
  Fail: "Fix",
  Skipped: "Not yet",
};

/**
 * Renders readiness checks with the fix next to the finding. Used by the setup wizard,
 * the Settings screen, and the Overview banner so there is one explanation of "am I configured?".
 */
@customElement("umbfy-em-readiness-panel")
export class UmbfyEmReadinessPanelElement extends UmbLitElement {
  @property({ type: Object })
  report?: ReadinessReportDto;

  /** Hide passing checks — used where the point is only "what is left to do". */
  @property({ type: Boolean, attribute: "actionable-only" })
  actionableOnly = false;

  @property({ type: Boolean })
  loading = false;

  override render() {
    if (this.loading) {
      return html`<p class="em-muted">Running readiness checks…</p>`;
    }

    if (!this.report) {
      return nothing;
    }

    const visible: ReadinessReportDto = this.actionableOnly
      ? {
          ...this.report,
          checks: this.report.checks.filter((c) => c.status === "Fail" || c.status === "Warn"),
        }
      : this.report;

    if (visible.checks.length === 0) {
      return html`<p class="em-success" data-testid="em-readiness-clear">
        Nothing to fix — ${this.report.passCount} checks passed.
      </p>`;
    }

    return html`
      <div class="summary" data-testid="em-readiness-summary">
        <span class="pill ${this.report.isReady ? "ok" : "bad"}">
          ${this.report.isReady ? "Ready" : "Blocked"}
        </span>
        <span>${this.report.headline}</span>
        <span class="counts em-meta">
          ${this.report.passCount} OK · ${this.report.warnCount} review · ${this.report.failCount} to fix
        </span>
      </div>
      ${groupByCategory(visible).map(
        (group) => html`
          <section class="group">
            <h4>${group.category}</h4>
            <ul>
              ${[...group.checks].sort(byActionPriority).map((check) => this.#renderCheck(check))}
            </ul>
          </section>
        `,
      )}
    `;
  }

  #renderCheck(check: ReadinessCheckDto) {
    return html`
      <li class=${check.status.toLowerCase()} data-check=${check.id}>
        <div class="head">
          <span class="badge ${check.status.toLowerCase()}">${STATUS_LABEL[check.status]}</span>
          <strong>${check.title}</strong>
          ${check.isBlocking && check.status === "Fail"
            ? html`<span class="blocking">blocks promotion</span>`
            : nothing}
        </div>
        <p>${check.detail}</p>
        ${check.fixHint ? html`<p class="fix">${check.fixHint}</p>` : nothing}
        ${check.fixPath || check.docsPath
          ? html`
              <div class="links">
                ${check.fixPath
                  ? html`<a href=${`${UMBFY_EM_SECTION_PATH}/${check.fixPath}`}>Open the screen that fixes this</a>`
                  : nothing}
                ${check.docsPath
                  ? html`<a href=${`${READINESS_DOCS_ROOT}${check.docsPath}`} target="_blank" rel="noopener noreferrer"
                      >Documentation</a
                    >`
                  : nothing}
              </div>
            `
          : nothing}
      </li>
    `;
  }

  static override styles = css`
    :host {
      display: grid;
      gap: var(--uui-size-space-4);
      color: var(--uui-color-text);
    }

    .em-muted {
      color: var(--uui-color-text-alt);
    }

    .em-meta {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .em-success {
      color: var(--uui-color-positive, var(--uui-color-current));
      margin: 0;
    }

    .summary {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-3);
    }

    .pill {
      border-radius: 999px;
      padding: 2px 10px;
      font-size: var(--uui-type-small-size);
      font-weight: 650;
      border: 1px solid currentColor;
    }

    .pill.ok {
      color: var(--uui-color-positive, var(--uui-color-current));
    }

    .pill.bad {
      color: var(--uui-color-danger);
    }

    h4 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-small-size);
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: var(--uui-color-text-alt);
    }

    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-3);
    }

    li {
      border: 1px solid var(--uui-color-border);
      border-left-width: 3px;
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3);
      display: grid;
      gap: var(--uui-size-space-1);
    }

    li.fail {
      border-left-color: var(--uui-color-danger);
    }

    li.warn {
      border-left-color: var(--uui-color-warning-standalone, var(--uui-color-warning));
    }

    li.pass {
      border-left-color: var(--uui-color-positive, var(--uui-color-current));
    }

    .head {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-2);
    }

    .badge {
      font-size: var(--uui-type-small-size);
      font-weight: 650;
      border-radius: var(--uui-border-radius);
      padding: 1px 6px;
      border: 1px solid currentColor;
    }

    .badge.fail {
      color: var(--uui-color-danger);
    }

    .badge.warn {
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
    }

    .badge.pass {
      color: var(--uui-color-positive, var(--uui-color-current));
    }

    .blocking {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-danger);
      border: 1px dashed currentColor;
      border-radius: var(--uui-border-radius);
      padding: 0 6px;
    }

    p {
      margin: 0;
      line-height: 1.45;
    }

    p.fix {
      color: var(--uui-color-text-alt);
    }

    .links {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
      margin-top: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfyEmReadinessPanelElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-readiness-panel": UmbfyEmReadinessPanelElement;
  }
}
