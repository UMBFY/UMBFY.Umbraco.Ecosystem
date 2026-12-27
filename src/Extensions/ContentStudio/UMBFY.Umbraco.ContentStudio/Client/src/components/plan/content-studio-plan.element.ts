import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { fetchContentStudioPlan, type ContentStudioPlan } from "../../api/content-studio-plan.api.js";
import { onRequestChange, requestAuth } from "../requests/content-requests.shared.js";
import { planNote, type PlanTopic } from "./plan-note.js";

/** Where a site is connected to UMBFY and its licences open. The Hub is installed together with this package. */
const HUB_HREF = "/umbraco/section/umbfy/view/licences";

/** Several notes can be on one screen. They share one question to the server. */
let shared: { at: number; plan: Promise<ContentStudioPlan> } | undefined;

/**
 * One sentence about the plan of this website, where it matters: how many pages are left, or that something is not included.
 * Shows nothing when there is nothing to know. The server decides; this only says it before anything is filled in.
 */
@customElement("umbfy-content-studio-plan")
export class ContentStudioPlanElement extends UmbLitElement {
  @property()
  topic: PlanTopic = "all";

  @state()
  private _plan?: ContentStudioPlan;

  #auth = requestAuth(this);
  #stopListening?: () => void;

  override connectedCallback() {
    super.connectedCallback();
    this.#stopListening = onRequestChange(() => {
      shared = undefined;
      void this.#load();
    });
    void this.#load();
  }

  override disconnectedCallback() {
    this.#stopListening?.();
    super.disconnectedCallback();
  }

  async #load() {
    if (!shared || Date.now() - shared.at > 10_000) shared = { at: Date.now(), plan: fetchContentStudioPlan(this.#auth) };
    try {
      this._plan = await shared.plan;
    } catch {
      // The form works without this note, and the server still checks the plan.
      shared = undefined;
    }
  }

  override render() {
    const note = planNote(this._plan, this.topic);
    const text = note?.text ?? (note?.term ? this.localize.term(note.term, ...(note.values ?? [])) : "");
    if (!note || !text) return nothing;
    const link = this._plan?.manageUrl
      ? { href: this._plan.manageUrl, term: "contentStudio_planChange", target: "_blank" }
      : note.tone === "warning"
        ? { href: HUB_HREF, term: "contentStudio_planOpenHub", target: "_self" }
        : undefined;
    return html`<p class=${note.tone} role="status" data-testid=${`cs-plan-${this.topic}`}>
      <uui-icon name=${note.tone === "warning" ? "icon-alert" : "icon-info"}></uui-icon>
      <span
        >${text}
        ${link
          ? html`<a href=${link.href} target=${link.target} rel="noopener">${this.localize.term(link.term)}</a>`
          : nothing}</span
      >
    </p>`;
  }

  static override styles = css`
    p {
      display: flex;
      align-items: start;
      gap: var(--uui-size-space-3);
      margin: 0 0 var(--uui-size-space-4);
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border: 1px solid var(--uui-color-divider-standalone);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt);
      color: var(--uui-color-text);
    }
    .warning {
      border-color: var(--uui-color-warning-standalone);
    }
    uui-icon {
      flex: none;
      margin-top: 3px;
    }
    a {
      color: var(--uui-color-interactive);
      white-space: nowrap;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-plan": ContentStudioPlanElement;
  }
}
