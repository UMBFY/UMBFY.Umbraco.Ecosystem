import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { ProfileProblem, ProfileStepStatus } from "./business-profile-checks.js";
import type { ProfileStepId } from "./business-profile-steps.js";

export type ProfileStepRowId = ProfileStepId | "website" | "use";

export interface ProfileStepRow {
  id: ProfileStepRowId;
  /** Localization keys below `contentStudio_`. */
  title: string;
  about: string;
  status: ProfileStepStatus;
  /** AI does noticeably worse without this step, so it counts for the progress. */
  needed?: boolean;
  notNeeded?: boolean;
  count?: { filled: number; total: number };
  /** What is missing or wrong; each one leads to its answer. */
  problems?: ProfileProblem[];
  /** What is missing when there is no single answer to go to. */
  hint?: string;
  action?: string;
  /** This account cannot do the step, or there is nothing to do. */
  locked?: boolean;
}

export interface ProfileStepGoDetail {
  id: ProfileStepRowId;
  path?: string;
}

const STATUS_TERMS: Record<ProfileStepStatus, string> = {
  done: "bpStatusDone",
  todo: "bpStatusTodo",
  problem: "bpStatusProblem",
  optional: "bpStepOptional",
};

/** The way from an empty profile to one that AI uses: every step, how far it is and what is missing. */
@customElement("umbfy-content-studio-profile-step-list")
export class ContentStudioProfileStepListElement extends UmbLitElement {
  @property({ attribute: false }) rows: ProfileStepRow[] = [];
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) busy = false;

  #term(key: string, ...values: (string | number)[]): string {
    return this.localize.term(`contentStudio_${key}`, ...values);
  }

  #go(id: ProfileStepRowId, path?: string): void {
    this.dispatchEvent(new CustomEvent<ProfileStepGoDetail>("profile-step-go", { detail: { id, path } }));
  }

  override render() {
    const needed = this.rows.filter((r) => r.needed);
    const done = needed.filter((r) => r.status === "done").length;
    const progress = this.#term("bpStepsProgress", done, needed.length);
    return html`<div class="top">
        <p>${this.#term("bpStepsIntro")}</p>
        <div class="progress">
          <strong>${progress}</strong>
          <div role="progressbar" aria-valuemin="0" aria-valuemax=${needed.length} aria-valuenow=${done} aria-label=${progress}>
            <span style=${`width:${needed.length ? Math.round((done / needed.length) * 100) : 0}%`}></span>
          </div>
        </div>
      </div>
      <ol>
        ${this.rows.map((row, index) => this.#renderRow(row, index + 1))}
      </ol>`;
  }

  #renderRow(row: ProfileStepRow, number: number) {
    const status = this.#term(row.notNeeded ? "bpStatusNotNeeded" : STATUS_TERMS[row.status]);
    return html`<li class=${row.status} data-testid=${`cs-profile-step-row-${row.id}`} data-status=${row.status}>
      <span class="mark" aria-hidden="true">${row.status === "done" ? html`<uui-icon name="icon-check"></uui-icon>` : number}</span>
      <div class="text">
        <h3>${this.#term(row.title)} <span class="status">${status}</span></h3>
        <p class="muted">${this.#term(row.about)}</p>
        ${row.count ? html`<p class="muted">${this.#term("bpStepAnswers", row.count.filled, row.count.total)}</p>` : nothing}
        ${row.hint ? html`<p class="hint"><uui-icon name="icon-alert" aria-hidden="true"></uui-icon>${this.#term(row.hint)}</p>` : nothing}
        ${row.problems?.length
          ? html`<ul>
              ${row.problems.map(
                (problem) => html`<li class=${problem.level}>
                  <button type="button" ?disabled=${this.readonly} @click=${() => this.#go(row.id, problem.path)}>
                    <uui-icon name="icon-alert" aria-hidden="true"></uui-icon>
                    <span>${this.#term(problem.text, ...(problem.values ?? []))}</span>
                  </button>
                </li>`,
              )}
            </ul>`
          : nothing}
      </div>
      ${this.#renderAction(row)}
    </li>`;
  }

  #renderAction(row: ProfileStepRow) {
    if (row.locked || row.notNeeded || (this.readonly && !row.count)) return nothing;
    const open = row.status === "todo" || row.status === "problem";
    const text = row.action ?? (row.status === "done" ? "bpChange" : row.count?.filled ? "bpContinue" : "bpStart");
    return html`<uui-button
      look=${open ? "secondary" : "default"}
      label=${`${this.#term(text)}: ${this.#term(row.title)}`}
      ?disabled=${this.busy}
      @click=${() => this.#go(row.id, row.problems?.[0]?.path)}
      >${this.#term(text)}</uui-button
    >`;
  }

  static override styles = css`
    :host {
      display: block;
      container-type: inline-size;
    }

    p,
    h3 {
      margin: 0;
    }

    .top {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-4) var(--uui-size-space-6);
      margin-bottom: var(--uui-size-space-5);
    }

    .top > p {
      flex: 1 1 20rem;
      max-width: 40rem;
    }

    .progress {
      flex: 0 1 15rem;
    }

    .progress div {
      height: 8px;
      margin-top: var(--uui-size-space-2);
      overflow: hidden;
      border-radius: 4px;
      background: var(--uui-color-surface-emphasis, #edecf5);
    }

    .progress span {
      display: block;
      height: 100%;
      border-radius: 4px;
      background: var(--uui-color-positive);
    }

    ol,
    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }

    ol > li {
      position: relative;
      display: grid;
      grid-template-columns: 2rem minmax(0, 1fr) auto;
      gap: var(--uui-size-space-4);
      padding-bottom: var(--uui-size-space-6);
    }

    ol > li:last-child {
      padding-bottom: 0;
    }

    /* The line that ties the steps together. */
    ol > li:not(:last-child)::before {
      position: absolute;
      top: 2rem;
      bottom: 0;
      left: calc(1rem - 1px);
      width: 2px;
      background: var(--uui-color-border);
      content: "";
    }

    ol > li.done:not(:last-child)::before {
      background: var(--uui-color-positive);
    }

    .mark {
      display: flex;
      align-items: center;
      justify-content: center;
      box-sizing: border-box;
      width: 2rem;
      height: 2rem;
      border: 2px solid var(--uui-color-border-emphasis);
      border-radius: 50%;
      background: var(--uui-color-surface);
      font-weight: 700;
    }

    .done > .mark {
      border-color: var(--uui-color-positive);
      background: var(--uui-color-positive);
      color: var(--uui-color-positive-contrast);
    }

    .todo > .mark {
      border-color: var(--uui-color-warning-standalone, #a17700);
    }

    .problem > .mark {
      border-color: var(--uui-color-danger);
      color: var(--uui-color-danger);
    }

    .text {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      padding-top: 4px;
    }

    h3 {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-2);
      font-size: var(--uui-type-default-size, 15px);
      font-weight: 700;
    }

    .status {
      padding: 0 var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: 1rem;
      font-size: 12px;
      font-weight: 600;
      line-height: 20px;
    }

    .done .status {
      border-color: var(--uui-color-positive);
      color: var(--uui-color-positive-standalone, var(--uui-color-positive));
    }

    .todo .status {
      border-color: var(--uui-color-warning-standalone, #a17700);
      color: var(--uui-color-warning-standalone, #a17700);
    }

    .problem .status {
      border-color: var(--uui-color-danger);
      color: var(--uui-color-danger);
    }

    .muted {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    ul button,
    .hint {
      display: flex;
      align-items: flex-start;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-1);
      padding: 0;
      border: 0;
      background: none;
      color: var(--uui-color-text);
      font: inherit;
      font-size: var(--uui-type-small-size);
      text-align: left;
    }

    ul button {
      text-decoration: underline;
      text-underline-offset: 2px;
      cursor: pointer;
    }

    ul button:disabled {
      text-decoration: none;
      cursor: default;
    }

    ul button:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: 2px;
    }

    ul uui-icon,
    .hint uui-icon {
      flex: none;
      margin-top: 2px;
      color: var(--uui-color-warning-standalone, #a17700);
    }

    ul .error uui-icon {
      color: var(--uui-color-danger);
    }

    ol > li > uui-button {
      align-self: start;
    }

    @container (max-width: 34rem) {
      ol > li {
        grid-template-columns: 2rem minmax(0, 1fr);
      }

      ol > li > uui-button {
        grid-column: 2;
        justify-self: start;
      }
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-profile-step-list": ContentStudioProfileStepListElement;
  }
}
