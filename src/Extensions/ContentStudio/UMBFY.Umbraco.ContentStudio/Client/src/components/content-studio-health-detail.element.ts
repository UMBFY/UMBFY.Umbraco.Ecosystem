import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  failedFindings,
  formatCoverage,
  formatScore,
  type ContentHealthAssessment,
  type ContentHealthFinding,
} from "../api/content-studio-health.api.js";
import { CATEGORY_TERMS, PRIORITY_TERMS, SEVERITY_TERMS, STATUS_TERMS, priorityColor, severityColor } from "./health-terms.js";

const NOT_ASSESSED_STATUSES = new Set(["unknown", "permissionRestricted", "evaluationError"]);

/**
 * Read-only presentation of one page's health assessment: scores, coverage, failed rules with remediation, and
 * the rules that could not be assessed. Shared by the dashboard and the document workspace view.
 */
@customElement("umbfy-content-studio-health-detail")
export class ContentStudioHealthDetailElement extends UmbLitElement {
  @property({ attribute: false })
  assessment?: ContentHealthAssessment;

  #term(map: Record<string, string>, id: string): string {
    const key = map[id];
    return key ? this.localize.term(key) : id;
  }

  override render() {
    const a = this.assessment;
    if (!a) return nothing;

    const failed = failedFindings(a.findings);
    const notAssessed = a.findings.filter((f) => NOT_ASSESSED_STATUSES.has(f.status));
    // Server-side scope notices (for example "no published version") explain why there is no score.
    const scopeNotices = a.findings.filter((f) => f.ruleId.startsWith("scope."));
    const passed = a.categoryScores.reduce((sum, c) => sum + c.passedRules, 0);
    const notApplicable = a.categoryScores.reduce((sum, c) => sum + c.notApplicableRules, 0);
    const score = formatScore(a.overallScore);

    return html`
      <div class="summary">
        <div class="metric">
          ${score === undefined
            ? html`<span class="metric-value muted">${this.localize.term("contentStudio_healthNoScore")}</span>`
            : html`<span class="metric-value">${score}<small>/100</small></span>`}
          <span class="metric-label">${this.localize.term("contentStudio_healthPageScore")}</span>
          ${a.insufficientEvidence
            ? html`<uui-tag look="secondary" color="warning"
                >${this.localize.term("contentStudio_healthInsufficient")}</uui-tag
              >`
            : nothing}
        </div>
        <div class="metric">
          <span class="metric-value">${formatCoverage(a.coverageRatio)}</span>
          <span class="metric-label">${this.localize.term("contentStudio_healthCoverage")}</span>
        </div>
        <div class="metric">
          <uui-tag look="primary" color=${priorityColor(a.priority)}
            >${this.#term(PRIORITY_TERMS, a.priority)}</uui-tag
          >
          <span class="metric-label">${this.localize.term("contentStudio_healthColPriority")}</span>
        </div>
      </div>

      ${a.insufficientEvidence
        ? html`<p class="meta" role="status">${this.localize.term("contentStudio_healthInsufficientHelp")}</p>`
        : nothing}
      ${scopeNotices.map(
        (f) => html`<p class="meta" role="status"><strong>${f.title}.</strong> ${f.explanation} ${f.remediation}</p>`,
      )}

      ${a.categoryScores.length
        ? html`<h4>${this.localize.term("contentStudio_healthCategoryScores")}</h4>
            <ul class="categories">
              ${a.categoryScores.map((c) => {
                const catScore = formatScore(c.score);
                return html`<li>
                  <span>${this.#term(CATEGORY_TERMS, c.category)}</span>
                  <strong>${catScore ?? this.localize.term("contentStudio_healthNoScore")}</strong>
                  <span class="meta-inline">${formatCoverage(c.coverageRatio)}</span>
                </li>`;
              })}
            </ul>`
        : nothing}

      <p class="meta">
        ${this.localize.term(
          "contentStudio_healthCounts",
          String(passed),
          String(notApplicable),
          String(notAssessed.length),
        )}
      </p>

      ${failed.length === 0
        ? html`<p class="ok" role="status">${this.localize.term("contentStudio_healthNoFindings")}</p>`
        : html`<ul class="findings">
            ${failed.map((f) => this.#renderFinding(f))}
          </ul>`}

      ${notAssessed.length
        ? html`<details class="not-assessed">
            <summary>${this.localize.term("contentStudio_healthNotAssessed")} (${notAssessed.length})</summary>
            <p class="meta">${this.localize.term("contentStudio_healthNotAssessedHelp")}</p>
            <ul class="findings">
              ${notAssessed.map((f) => this.#renderFinding(f, true))}
            </ul>
          </details>`
        : nothing}

      <p class="meta">
        ${this.localize.term("contentStudio_healthPolicy")}: <code>${a.scoringPolicyVersion}</code> ·
        ${this.localize.term("contentStudio_healthAssessedAt")}: ${new Date(a.assessedUtc).toLocaleString()}
      </p>
    `;
  }

  #renderFinding(f: ContentHealthFinding, showStatus = false) {
    return html`<li class="finding">
      <div class="finding-head">
        <uui-tag look="primary" color=${severityColor(f.severity)}>${this.#term(SEVERITY_TERMS, f.severity)}</uui-tag>
        <uui-tag look="secondary">${this.#term(CATEGORY_TERMS, f.category)}</uui-tag>
        ${showStatus ? html`<uui-tag look="secondary" color="warning">${this.#term(STATUS_TERMS, f.status)}</uui-tag>` : nothing}
        <strong>${f.title}</strong>
      </div>
      <p>${f.explanation}</p>
      ${f.propertyAlias
        ? html`<p class="meta">${this.localize.term("contentStudio_healthProperty")}: <code>${f.propertyAlias}</code></p>`
        : nothing}
      ${f.evidenceSummary
        ? html`<p class="meta">${this.localize.term("contentStudio_healthEvidence")}: ${f.evidenceSummary}</p>`
        : nothing}
      ${f.remediation
        ? html`<p class="remediation">
            <strong>${this.localize.term("contentStudio_healthRemediation")}:</strong> ${f.remediation}
          </p>`
        : nothing}
    </li>`;
  }

  static override styles = [
    css`
      :host {
        display: block;
      }

      .summary {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-layout-1);
        margin-bottom: var(--uui-size-space-4);
      }

      .metric {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        align-items: flex-start;
      }

      .metric-value {
        font-size: var(--uui-type-h3-size);
        font-weight: 600;
      }

      .metric-value small {
        font-size: var(--uui-type-small-size);
        font-weight: 400;
        color: var(--uui-color-text-alt);
      }

      .muted,
      .metric-label,
      .meta,
      .meta-inline {
        color: var(--uui-color-text-alt);
      }

      .meta {
        margin: var(--uui-size-space-3) 0 0;
      }

      h4 {
        margin: var(--uui-size-space-4) 0 var(--uui-size-space-2);
      }

      .categories {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
        gap: var(--uui-size-space-2);
      }

      .categories li {
        display: flex;
        gap: var(--uui-size-space-3);
        align-items: baseline;
        justify-content: space-between;
      }

      .findings {
        list-style: none;
        margin: var(--uui-size-space-4) 0 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }

      .finding {
        border-left: 3px solid var(--uui-color-border-emphasis);
        padding-left: var(--uui-size-space-4);
      }

      .finding-head {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      .finding p {
        margin: var(--uui-size-space-2) 0 0;
      }

      .remediation {
        color: var(--uui-color-text);
      }

      .ok {
        color: var(--uui-color-positive-standalone);
      }

      .not-assessed {
        margin-top: var(--uui-size-space-4);
      }

      .not-assessed summary {
        cursor: pointer;
        font-weight: 600;
      }
    `,
  ];
}

export default ContentStudioHealthDetailElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-health-detail": ContentStudioHealthDetailElement;
  }
}
