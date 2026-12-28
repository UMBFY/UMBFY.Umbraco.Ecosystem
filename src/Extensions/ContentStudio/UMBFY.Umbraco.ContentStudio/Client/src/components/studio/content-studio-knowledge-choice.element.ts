import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { findSources, leaveOut, rememberSources, type KnowledgeSourceName } from "./knowledge-sources.js";

/**
 * Which pages and notes AI may read for this text. Closed at first, because all of them is the right answer for most
 * people. Fires `umbfy-knowledge-change` with the ids to leave out.
 */
@customElement("umbfy-content-studio-knowledge-choice")
export class ContentStudioKnowledgeChoiceElement extends UmbLitElement {
  @property({ attribute: false })
  sources: readonly KnowledgeSourceName[] = [];

  @property({ attribute: false })
  excluded: readonly string[] = [];

  @state()
  private _known: KnowledgeSourceName[] = [];

  @state()
  private _search = "";

  override willUpdate(changed: Map<PropertyKey, unknown>) {
    if (changed.has("sources")) this._known = rememberSources(this._known, this.sources);
  }

  #set(ids: readonly string[], use: boolean) {
    this.dispatchEvent(new CustomEvent("umbfy-knowledge-change", { detail: leaveOut(this.excluded, ids, use) }));
  }

  override render() {
    const total = this._known.length;
    if (!total) return nothing;
    const used = this._known.filter((s) => !this.excluded.includes(s.id)).length;
    const found = findSources(this._known, this._search);
    const ids = found.map((s) => s.id);
    const languages = new Set(this._known.map((s) => s.culture)).size > 1;
    return html`<details data-testid="cs-knowledge-choice">
      <summary>
        ${this.localize.term("contentStudio_knowledgeChoice")}
        <span class="muted">
          ${used === total
            ? this.localize.term("contentStudio_knowledgeChoiceAll", String(total))
            : this.localize.term("contentStudio_knowledgeChoiceSome", String(used), String(total))}
        </span>
      </summary>
      <p class="muted">${this.localize.term("contentStudio_knowledgeChoiceHelp")}</p>
      <div class="tools">
        <uui-input
          type="search"
          label=${this.localize.term("contentStudio_knowledgeChoiceSearch")}
          placeholder=${this.localize.term("contentStudio_knowledgeChoiceSearch")}
          .value=${this._search}
          @input=${(e: Event) => (this._search = (e.target as HTMLInputElement).value)}
        ></uui-input>
        <uui-button compact label=${this.localize.term("contentStudio_knowledgeChoiceSelectAll")} @click=${() => this.#set(ids, true)}></uui-button>
        <uui-button compact label=${this.localize.term("contentStudio_knowledgeChoiceSelectNone")} @click=${() => this.#set(ids, false)}></uui-button>
      </div>
      ${found.length
        ? html`<ul>
            ${found.map((s) => {
              const name = s.name || this.localize.term("contentStudio_knowledgeChoiceNoName");
              return html`<li>
                <uui-checkbox
                  label=${name}
                  ?checked=${!this.excluded.includes(s.id)}
                  @change=${(e: Event) => this.#set([s.id], (e.target as HTMLInputElement).checked)}
                  >${name}${languages && s.culture ? html` <span class="muted">(${s.culture})</span>` : nothing}</uui-checkbox
                >
              </li>`;
            })}
          </ul>`
        : html`<p class="muted" role="status">${this.localize.term("contentStudio_knowledgeChoiceNothing")}</p>`}
    </details>`;
  }

  static override styles = css`
    :host {
      display: block;
    }

    summary {
      cursor: pointer;
      font-weight: 600;
    }

    summary .muted {
      font-weight: 400;
    }

    .muted {
      color: var(--uui-color-text-alt);
    }

    p {
      margin: var(--uui-size-space-3) 0;
    }

    .tools {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-2);
    }

    uui-input {
      flex: 0 1 20rem;
    }

    ul {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(16rem, 1fr));
      gap: 0 var(--uui-size-space-5);
      max-height: 18rem;
      margin: var(--uui-size-space-3) 0 0;
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      overflow-y: auto;
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      list-style: none;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-knowledge-choice": ContentStudioKnowledgeChoiceElement;
  }
}
