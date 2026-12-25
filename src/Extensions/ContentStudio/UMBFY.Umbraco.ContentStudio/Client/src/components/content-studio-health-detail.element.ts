import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import {
  failedFindings,
  formatScore,
  type ContentHealthAssessment,
  type ContentHealthCategoryScore,
  type ContentHealthFinding,
} from "../api/content-studio-health.api.js";
import { CONTENT_STUDIO_REQUEST_MODAL } from "../modals/content-request.modal.token.js";
import {
  CATEGORY_TERMS,
  LEVEL_TERMS,
  RULES,
  SEVERITY_TERMS,
  STATUS_TERMS,
  ruleTerm,
  ruleValues,
  scoreLevel,
  severityColor,
  type RulePart,
} from "./health-terms.js";

const NOT_ASSESSED_STATUSES = new Set(["unknown", "permissionRestricted", "evaluationError"]);

/**
 * What the check of one page found: the score, what to improve and how, and what is fine already. Shared by the
 * dashboard and the page editor.
 */
@customElement("umbfy-content-studio-health-detail")
export class ContentStudioHealthDetailElement extends UmbLitElement {
  @property({ attribute: false })
  assessment?: ContentHealthAssessment;

  #term(map: Record<string, string>, id: string): string {
    const key = map[id];
    return key ? this.localize.term(key) : id;
  }

  /** The text for this rule in plain language, or the server's own for a rule this version does not know. */
  #text(f: ContentHealthFinding, part: RulePart, fallback: string): string {
    const rule = RULES[f.ruleId];
    return rule ? this.localize.term(ruleTerm(rule, part), ...ruleValues(f.evidenceSummary)) : fallback;
  }

  async #writeWithAi(operation: string) {
    const a = this.assessment;
    if (!a) return;
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_REQUEST_MODAL, {
        data: { contentKey: a.contentKey, culture: a.culture ?? undefined, operation },
      })
      .onSubmit()
      .catch(() => undefined);
  }

  override render() {
    const a = this.assessment;
    if (!a) return nothing;

    const failed = failedFindings(a.findings);
    const passed = a.findings.filter((f) => f.status === "pass");
    const notAssessed = a.findings.filter((f) => NOT_ASSESSED_STATUSES.has(f.status));
    // Server-side scope notices (for example "no published version") explain why there is no score.
    const scopeNotices = a.findings.filter((f) => f.ruleId.startsWith("scope."));

    return html`
      ${this.#renderScore(a, failed.length)}
      ${scopeNotices.map(
        (f) => html`<p class="muted" role="status"><strong>${f.title}.</strong> ${f.explanation} ${f.remediation}</p>`,
      )}
      ${a.categoryScores.length
        ? html`<ul class="categories">
            ${a.categoryScores.map((c) => this.#renderCategory(c))}
          </ul>`
        : nothing}
      ${failed.length
        ? html`<h4>${this.localize.term("contentStudio_healthToImprove")}</h4>
            <ul class="findings">
              ${failed.map((f) => this.#renderFinding(f))}
            </ul>`
        : nothing}
      ${passed.length
        ? html`<details>
            <summary>${this.localize.term("contentStudio_healthPassed", String(passed.length))}</summary>
            <ul class="names">
              ${passed.map(
                (f) => html`<li><uui-icon name="icon-check"></uui-icon> ${this.#text(f, "Name", f.title)}</li>`,
              )}
            </ul>
          </details>`
        : nothing}
      ${notAssessed.length
        ? html`<details>
            <summary>${this.localize.term("contentStudio_healthNotAssessed", String(notAssessed.length))}</summary>
            <p class="muted">${this.localize.term("contentStudio_healthNotAssessedHelp")}</p>
            <ul class="names">
              ${notAssessed.map(
                (f) => html`<li>${this.#text(f, "Name", f.title)} <span class="muted">· ${this.#term(STATUS_TERMS, f.status)}</span></li>`,
              )}
            </ul>
          </details>`
        : nothing}
      <p class="muted small">
        ${this.localize.term(
          "contentStudio_healthAssessedAt",
          this.localize.date(a.assessedUtc, { dateStyle: "medium", timeStyle: "short" }),
        )}
      </p>
    `;
  }

  #renderScore(a: ContentHealthAssessment, problems: number) {
    const score = formatScore(a.overallScore);
    const level = scoreLevel(a.overallScore);
    return html`<div class="score" data-level=${level} data-testid="cs-health-score">
      <div class="ring" style=${`--score: ${score ?? 0}`} role="img"
        aria-label=${score ? this.localize.term("contentStudio_healthScoreOf", score) : this.localize.term(LEVEL_TERMS.none)}>
        <span>${score ?? "–"}</span>
      </div>
      <div>
        <strong class="verdict">${this.localize.term(LEVEL_TERMS[level])}</strong>
        <p>
          ${a.insufficientEvidence
            ? this.localize.term("contentStudio_healthInsufficientHelp")
            : problems === 0
              ? this.localize.term("contentStudio_healthNoFindings")
              : problems === 1
                ? this.localize.term("contentStudio_healthOneProblem")
                : this.localize.term("contentStudio_healthProblems", String(problems))}
        </p>
      </div>
    </div>`;
  }

  #renderCategory(c: ContentHealthCategoryScore) {
    const score = formatScore(c.score);
    const checked = c.passedRules + c.failedRules;
    return html`<li data-level=${scoreLevel(c.score)}>
      <span class="category-name">${this.#term(CATEGORY_TERMS, c.category)}</span>
      <span class="category-score">${score ?? this.localize.term("contentStudio_healthNoScore")}</span>
      <span class="bar" aria-hidden="true"><span style=${`width: ${score ?? 0}%`}></span></span>
      <span class="muted small">
        ${checked
          ? this.localize.term("contentStudio_healthChecksFine", String(c.passedRules), String(checked))
          : this.localize.term("contentStudio_healthNothingToCheck")}
      </span>
    </li>`;
  }

  #renderFinding(f: ContentHealthFinding) {
    const ai = RULES[f.ruleId]?.ai;
    const fields = f.fieldNames ?? [];
    return html`<li class="finding" data-severity=${f.severity} data-testid="cs-health-finding">
      <div class="finding-text">
        <div class="finding-head">
          <strong>${this.#text(f, "Problem", f.title)}</strong>
          <uui-tag look="secondary" color=${severityColor(f.severity)}>${this.#term(SEVERITY_TERMS, f.severity)}</uui-tag>
        </div>
        <p class="muted">${this.#text(f, "Why", f.explanation)}</p>
        <p>${this.#text(f, "Fix", f.remediation)}</p>
        ${fields.length
          ? html`<p class="small">
              <span class="muted">${this.localize.term(fields.length === 1 ? "contentStudio_healthField" : "contentStudio_healthFields")}</span>
              ${fields.join(", ")}
            </p>`
          : nothing}
      </div>
      ${ai
        ? html`<uui-button
            look="outline"
            data-testid="cs-health-ai"
            label=${this.localize.term("contentStudio_healthWriteWithAi")}
            @click=${() => void this.#writeWithAi(ai)}
          ></uui-button>`
        : nothing}
    </li>`;
  }

  static override styles = [
    css`
      :host {
        display: block;
      }

      [data-level="good"] {
        --level: var(--uui-color-positive);
      }
      [data-level="fair"] {
        --level: var(--uui-color-warning);
      }
      [data-level="poor"] {
        --level: var(--uui-color-danger);
      }
      [data-level="none"] {
        --level: var(--uui-color-border-emphasis);
      }

      p,
      ul {
        margin: 0;
        padding: 0;
      }

      ul {
        list-style: none;
      }

      .muted {
        color: var(--uui-color-text-alt);
      }

      .small {
        font-size: var(--uui-type-small-size);
      }

      .score {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-5);
      }

      .ring {
        display: grid;
        place-items: center;
        flex: none;
        width: 5.5rem;
        height: 5.5rem;
        border-radius: 50%;
        background: conic-gradient(var(--level) calc(var(--score) * 1%), var(--uui-color-surface-alt) 0);
      }

      .ring span {
        display: grid;
        place-items: center;
        width: 4.25rem;
        height: 4.25rem;
        border-radius: 50%;
        background: var(--uui-color-surface);
        font-size: 1.6rem;
        font-weight: 700;
      }

      .verdict {
        font-size: var(--uui-type-h4-size);
      }

      .categories {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr));
        gap: var(--uui-size-space-4);
        margin-top: var(--uui-size-space-5);
      }

      .categories li {
        display: grid;
        grid-template-columns: 1fr auto;
        align-items: baseline;
        gap: var(--uui-size-space-2) var(--uui-size-space-3);
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }

      .category-name {
        font-weight: 600;
      }

      .category-score {
        font-weight: 700;
      }

      .bar,
      .categories .small {
        grid-column: 1 / -1;
      }

      .bar {
        height: 6px;
        overflow: hidden;
        border-radius: 3px;
        background: var(--uui-color-surface-alt);
      }

      .bar span {
        display: block;
        height: 100%;
        background: var(--level);
      }

      h4 {
        margin: var(--uui-size-space-6) 0 var(--uui-size-space-3);
      }

      .findings {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }

      .finding {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        border: 1px solid var(--uui-color-border);
        border-left: 4px solid var(--uui-color-border-emphasis);
        border-radius: var(--uui-border-radius);
      }

      .finding[data-severity="critical"] {
        border-left-color: var(--uui-color-danger);
      }

      .finding[data-severity="warning"] {
        border-left-color: var(--uui-color-warning);
      }

      .finding-text {
        flex: 1 1 22rem;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        max-width: 48rem;
      }

      .finding-head {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
      }

      details {
        margin-top: var(--uui-size-space-5);
      }

      summary {
        cursor: pointer;
        font-weight: 600;
      }

      details > p,
      .names {
        margin-top: var(--uui-size-space-3);
      }

      .names li {
        padding: var(--uui-size-space-1) 0;
      }

      .names uui-icon {
        color: var(--uui-color-positive-standalone);
      }

      details + p {
        margin-top: var(--uui-size-space-5);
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
