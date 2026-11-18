import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  fetchGettingStarted,
  HELP_TOPICS,
  nextStep,
  progressLabel,
  progressPercent,
  stepHref,
  type GettingStartedStatus,
  type GettingStartedStep,
  type GettingStartedWebsite,
} from "../api/getting-started.api.js";

/**
 * "Getting Started" dashboard (Content section, SK v1 #267): a setup checklist per website, read from the
 * website's content, plus a Help guide. Nothing is forced or stored: it is a tab editors can reopen any time,
 * and each step opens the editor where the work is done.
 */
@customElement("umbfy-sk-getting-started")
export class UmbfyGettingStartedElement extends UmbLitElement {
  @state() private _status?: GettingStartedStatus;
  @state() private _loadError = false;
  @state() private _loading = false;
  @state() private _openHelp = new Set<string>();

  #getConfig?: StarterKitAuthConfigProvider;

  override async connectedCallback(): Promise<void> {
    super.connectedCallback();
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("No auth context");
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      await this.#load();
    } catch {
      this._loadError = true;
    }
  }

  async #load(): Promise<void> {
    if (!this.#getConfig) return;
    this._loading = true;
    try {
      this._status = await fetchGettingStarted(this.#getConfig);
      this._loadError = false;
    } catch {
      this._loadError = true;
    } finally {
      this._loading = false;
    }
  }

  #toggleHelp(id: string): void {
    const next = new Set(this._openHelp);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._openHelp = next;
  }

  override render() {
    return html`
      <div class="layout">
        <header class="intro">
          <h2>Getting Started</h2>
          <p>
            The steps to a finished website, checked against what each website already has. Come back here any time; the list
            updates as you work.
          </p>
          <uui-button look="secondary" label="Check again" ?disabled=${this._loading} .state=${this._loading ? "waiting" : undefined}
            @click=${() => void this.#load()}>Check again</uui-button>
        </header>
        ${this.#renderChecklists()}
        ${this.#renderHelp()}
      </div>
    `;
  }

  #renderChecklists() {
    if (this._loadError) {
      return html`<uui-box><p class="error" role="alert">The setup status could not be loaded. Reload the page and try again.</p></uui-box>`;
    }

    const status = this._status;
    if (!status) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;

    if (status.websites.length === 0) {
      const create = status.createWebsite;
      return html`
        <uui-box headline="Your first website">
          <p>There is no website yet${status.canCreateSites ? "" : " that you can open"}.</p>
          ${create ? html`<ol class="steps">${this.#renderStep(create, true)}</ol>` : nothing}
        </uui-box>
      `;
    }

    return html`${status.websites.map((site) => this.#renderWebsite(site))}`;
  }

  #renderWebsite(site: GettingStartedWebsite) {
    const next = nextStep(site);
    const percent = progressPercent(site);
    const label = progressLabel(site);
    return html`
      <uui-box headline=${site.name}>
        <div slot="header-actions">
          ${site.isComplete
            ? html`<uui-tag color="positive" look="primary">Ready</uui-tag>`
            : html`<uui-tag color="default" look="secondary">${label}</uui-tag>`}
        </div>
        <div class="progress" role="progressbar" aria-label=${`${site.name}: ${label}`} aria-valuemin="0" aria-valuemax="100"
          aria-valuenow=${percent}>
          <span style=${`width:${percent}%`}></span>
        </div>
        <ol class="steps">${site.steps.map((step) => this.#renderStep(step, step === next))}</ol>
      </uui-box>
    `;
  }

  #renderStep(step: GettingStartedStep, isNext: boolean) {
    const href = stepHref(step);
    const state = step.done ? "done" : isNext ? "next" : "todo";
    return html`
      <li class="step step--${state}">
        <uui-icon name=${step.done ? "icon-check" : "icon-circle-dotted"} aria-hidden="true"></uui-icon>
        <div class="step__body">
          <div class="step__title">
            <strong>${step.title}</strong>
            ${step.optional ? html`<uui-tag look="secondary">Optional</uui-tag>` : nothing}
            <span class="visually-hidden">${step.done ? "Done" : "Not done"}</span>
          </div>
          <p class="muted">${step.description}</p>
          ${!step.done && step.hint ? html`<p class="hint">${step.hint}</p>` : nothing}
        </div>
        ${href
          ? html`<uui-button look=${isNext && !step.done ? "primary" : "secondary"} label=${step.actionLabel}
              href=${new URL(href, document.baseURI).toString()}>${step.actionLabel}</uui-button>`
          : nothing}
      </li>
    `;
  }

  #renderHelp() {
    return html`
      <uui-box headline="Help">
        <p class="muted">Short answers to the questions editors ask first.</p>
        <div class="help">
          ${HELP_TOPICS.map((topic) => {
            const open = this._openHelp.has(topic.id);
            return html`
              <section class="help__topic">
                <h3>
                  <button type="button" class="help__toggle" aria-expanded=${open ? "true" : "false"}
                    aria-controls=${`help-${topic.id}`} @click=${() => this.#toggleHelp(topic.id)}>
                    <uui-icon name=${open ? "icon-navigation-down" : "icon-navigation-right"} aria-hidden="true"></uui-icon>
                    ${topic.title}
                  </button>
                </h3>
                <div id=${`help-${topic.id}`} ?hidden=${!open}>
                  <p>${topic.summary}</p>
                  <ul>${topic.points.map((p) => html`<li>${p}</li>`)}</ul>
                </div>
              </section>
            `;
          })}
        </div>
      </uui-box>
    `;
  }

  static override styles = [
    css`
      :host {
        display: block;
        padding: var(--uui-size-layout-1);
      }
      .layout {
        display: grid;
        gap: var(--uui-size-space-5);
        max-width: 960px;
      }
      .intro h2 {
        margin: 0 0 var(--uui-size-space-2);
      }
      .intro p {
        margin: 0 0 var(--uui-size-space-3);
        max-width: 65ch;
      }
      .progress {
        height: 6px;
        border-radius: 3px;
        background: var(--uui-color-surface-alt);
        overflow: hidden;
        margin-bottom: var(--uui-size-space-4);
      }
      .progress span {
        display: block;
        height: 100%;
        background: var(--uui-color-positive);
      }
      .steps {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-3);
      }
      .step {
        display: grid;
        grid-template-columns: auto 1fr auto;
        gap: var(--uui-size-space-4);
        align-items: start;
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }
      .step--next {
        border-color: var(--uui-color-interactive-emphasis);
        box-shadow: 0 0 0 1px var(--uui-color-interactive-emphasis);
      }
      .step--done uui-icon {
        color: var(--uui-color-positive);
      }
      .step__title {
        display: flex;
        gap: var(--uui-size-space-2);
        align-items: center;
        flex-wrap: wrap;
      }
      .step__body p {
        margin: var(--uui-size-space-1) 0 0;
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .hint {
        color: var(--uui-color-warning-standalone);
      }
      .error {
        color: var(--uui-color-danger-standalone);
      }
      .help {
        display: grid;
        gap: var(--uui-size-space-2);
      }
      .help__topic h3 {
        margin: 0;
        font-size: inherit;
      }
      .help__toggle {
        display: flex;
        gap: var(--uui-size-space-2);
        align-items: center;
        width: 100%;
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: inherit;
        font: inherit;
        font-weight: 600;
        text-align: start;
        cursor: pointer;
      }
      .help__toggle:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .help__topic [id] {
        padding: 0 var(--uui-size-space-4) var(--uui-size-space-2);
      }
      .visually-hidden {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip: rect(0 0 0 0);
        white-space: nowrap;
      }
      @media (max-width: 640px) {
        .step {
          grid-template-columns: auto 1fr;
        }
        .step uui-button {
          grid-column: 2;
          justify-self: start;
        }
      }
    `,
  ];
}

export default UmbfyGettingStartedElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-getting-started": UmbfyGettingStartedElement;
  }
}
