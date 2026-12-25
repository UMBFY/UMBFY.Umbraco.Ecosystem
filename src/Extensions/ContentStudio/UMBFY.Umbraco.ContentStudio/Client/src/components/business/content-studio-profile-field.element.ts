import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UmbInputMediaElement } from "@umbraco-cms/backoffice/media";
import "@umbraco-cms/backoffice/media";
import type { BusinessClaimItem, NamedBusinessItem } from "../../api/content-studio-business-profiles.api.js";
import type { ProfileProblem } from "./business-profile-checks.js";
import { addWords, isEssential, isFilled, normaliseColour, type ProfileField } from "./business-profile-steps.js";

/** The value as a row with two boxes: a name or a sentence, and something about it. */
interface Row {
  main: string;
  detail: string;
}

/**
 * One question of the business profile: what is asked, why, an example, and the box or list to answer it.
 * It never changes the value it gets; it tells the form about a new one with `profile-field-change`.
 */
@customElement("umbfy-content-studio-profile-field")
export class ContentStudioProfileFieldElement extends UmbLitElement {
  @property({ attribute: false }) field?: ProfileField;
  @property({ attribute: false }) value: unknown;
  @property({ type: Boolean }) readonly = false;
  /** Shown in an empty box instead of the example, such as the text of the default language. */
  @property() fallback = "";
  /** What is wrong with or missing in this answer. */
  @property({ attribute: false }) problems: readonly ProfileProblem[] = [];
  /** Shows the problems at once. Otherwise they wait until the person leaves the answer, so nobody is corrected while typing. */
  @property({ type: Boolean }) checked = false;
  @state() private _left = false;
  @state() private _typed = "";
  @state() private _problem = "";

  #focusRow = -1;

  #change(value: unknown): void {
    this._problem = "";
    this.dispatchEvent(new CustomEvent("profile-field-change", { detail: { path: this.field!.path, value } }));
  }

  #term(key: string | undefined): string {
    return key ? this.localize.term(`contentStudio_${key}`) : "";
  }

  #example(key: string | undefined): string {
    const example = this.#term(key);
    return example ? this.localize.term("contentStudio_bpExample", example) : "";
  }

  /** Lit uses the same element for another question when the step changes; what belonged to the old one must go. */
  override willUpdate(changed: Map<PropertyKey, unknown>): void {
    const before = changed.get("field") as ProfileField | undefined;
    if (!before || before.path === this.field?.path) return;
    this._left = false;
    this._typed = "";
    this._problem = "";
  }

  /** Brings the person to this answer, for example from the list of missing answers. */
  async focusAnswer(): Promise<void> {
    await this.updateComplete;
    this.scrollIntoView({ block: "center" });
    this.renderRoot.querySelector<HTMLElement>(".answer uui-input, .answer uui-textarea, .answer uui-button, .answer umb-input-media")?.focus();
  }

  #onLeave(e: FocusEvent): void {
    const answer = e.currentTarget as HTMLElement;
    if (!answer.contains(e.relatedTarget as Node | null)) this._left = true;
  }

  get #shown(): readonly ProfileProblem[] {
    return this.readonly || !(this.checked || this._left) ? [] : this.problems;
  }

  get #wrong(): boolean {
    return this.#shown.some((p) => p.level === "error");
  }

  override updated(): void {
    if (this.#focusRow < 0) return;
    const rows = this.renderRoot.querySelectorAll<HTMLElement>("[data-row-main]");
    rows[this.#focusRow]?.focus();
    this.#focusRow = -1;
  }

  override render() {
    const field = this.field;
    if (!field) return nothing;
    return html`<div class="field" data-testid=${`cs-profile-${field.path}`} role="group" aria-labelledby="label" aria-describedby="help">
      <div class="question">
        <span id="label" class="label"
          >${this.#term(field.label)}
          ${isEssential(field.path) && !this.fallback
            ? html`<span class="tag">${this.#term("bpImportant")}</span>`
            : nothing}</span
        >
        <span id="help" class="help">${this.#term(field.help)}</span>
        ${this.readonly ? nothing : this.#renderExamples(field)}
      </div>
      <div class="answer" @focusout=${this.#onLeave}>
        ${this.#renderAnswer(field)} ${this.readonly ? nothing : this.#renderIdeas(field)}
        ${this._problem ? html`<p class="problem error" role="alert">${this._problem}</p>` : nothing}
        ${this.#shown.map(
          (problem) => html`<p class="problem ${problem.level}" role=${problem.level === "error" ? "alert" : "status"}>
            <uui-icon name=${problem.level === "advice" ? "icon-info" : "icon-alert"} aria-hidden="true"></uui-icon>
            <span>${this.localize.term(`contentStudio_${problem.text}`, ...(problem.values ?? []))}</span>
          </p>`,
        )}
      </div>
    </div>`;
  }

  /** Open while an important question has no answer; otherwise one click away. */
  #renderExamples(field: ProfileField) {
    const examples = this.#term(field.examples).split("|").filter(Boolean);
    if (!examples.length) return nothing;
    return html`<details ?open=${isEssential(field.path) && !this.fallback && !isFilled(this.value)}>
      <summary>${this.#term("bpSeeExamples")}</summary>
      <ul>
        ${examples.map((example) => {
          const split = example.indexOf(": ");
          return html`<li><strong>${example.slice(0, split)}</strong>${example.slice(split + 2)}</li>`;
        })}
      </ul>
    </details>`;
  }

  #renderAnswer(field: ProfileField) {
    switch (field.kind) {
      case "line":
      case "text":
        return this.#renderText(field);
      case "words":
        return this.#renderWords(field);
      case "sentences":
        return this.#renderRows(
          field,
          this.#list<string>().map((main) => ({ main, detail: "" })),
          (rows) => rows.map((r) => r.main),
        );
      case "named":
        return this.#renderRows(
          field,
          this.#list<NamedBusinessItem>().map((r) => ({ main: r.name ?? "", detail: r.description ?? "" })),
          (rows) => rows.map((r) => ({ name: r.main, description: r.detail })),
        );
      case "claims":
        return this.#renderRows(
          field,
          this.#list<BusinessClaimItem>().map((r) => ({ main: r.text ?? "", detail: r.notes ?? "" })),
          (rows) => rows.map((r) => ({ text: r.main, notes: r.detail })),
        );
      case "colours":
        return this.#renderColours(field);
      case "logos":
        return this.#renderLogos();
    }
  }

  #list<T>(): T[] {
    return Array.isArray(this.value) ? (this.value as T[]) : [];
  }

  #renderText(field: ProfileField) {
    const value = typeof this.value === "string" ? this.value : "";
    const label = this.#term(field.label);
    const placeholder = this.fallback || this.#example(field.example);
    const changed = (e: Event) => this.#change((e.target as HTMLInputElement).value);
    return field.kind === "text"
      ? html`<uui-textarea
          label=${label}
          rows="3"
          auto-height
          placeholder=${placeholder}
          .value=${value}
          ?error=${this.#wrong}
          ?readonly=${this.readonly}
          @input=${changed}
        ></uui-textarea>`
      : html`<uui-input label=${label} placeholder=${placeholder} .value=${value} ?error=${this.#wrong} ?readonly=${this.readonly} @input=${changed}></uui-input>`;
  }

  #renderWords(field: ProfileField) {
    const words = this.#list<string>();
    return html`${words.length
        ? html`<ul class="words">
            ${words.map(
              (word, index) => html`<li>
                <span>${word}</span>
                ${this.readonly
                  ? nothing
                  : html`<button
                      type="button"
                      aria-label=${this.localize.term("contentStudio_bpRemoveNamed", word)}
                      @click=${() => this.#change(words.filter((_, i) => i !== index))}
                    >
                      <uui-icon name="icon-delete"></uui-icon>
                    </button>`}
              </li>`,
            )}
          </ul>`
        : this.readonly
          ? html`<p class="none">${this.#term("bpNothing")}</p>`
          : nothing}
      ${this.readonly
        ? nothing
        : html`<div class="add">
            <uui-input
              label=${this.#term(field.label)}
              placeholder=${this.#example(field.example)}
              .value=${this._typed}
              @input=${(e: Event) => (this._typed = (e.target as HTMLInputElement).value)}
              @keydown=${(e: KeyboardEvent) => {
                if (e.key !== "Enter") return;
                e.preventDefault();
                this.#addTyped();
              }}
              @change=${() => this.#addTyped()}
            ></uui-input>
            <uui-button look="secondary" label=${this.#term("bpAdd")} @click=${() => this.#addTyped()}></uui-button>
          </div>`}`;
  }

  /** Also runs when the box is left, so a word that was typed but not added is not lost on save. */
  #addTyped(): void {
    if (!this._typed.trim()) return;
    const words = this.#list<string>();
    const next = addWords(words, this._typed);
    this._typed = "";
    if (next.length !== words.length) this.#change(next);
  }

  #renderRows(field: ProfileField, rows: Row[], store: (rows: Row[]) => unknown[]) {
    const update = (index: number, part: Partial<Row>) =>
      this.#change(store(rows.map((row, i) => (i === index ? { ...row, ...part } : row))));
    const label = this.#term(field.label);
    // An empty first row shows at once what belongs here; it is only stored when something is typed.
    const shown = rows.length || this.readonly ? rows : [{ main: "", detail: "" }];
    if (!shown.length) return html`<p class="none">${this.#term("bpNothing")}</p>`;
    const long = field.kind === "sentences" && field.path.endsWith("exampleApprovedContent");
    return html`<ul class="rows">
        ${shown.map((row, index) => {
          const change = (part: Partial<Row>) => (rows.length ? update(index, part) : this.#change(store([{ ...row, ...part }])));
          const typed = (e: Event) => change({ main: (e.target as HTMLInputElement).value });
          return html`<li>
            <div class="row-boxes">
              ${long
                ? html`<uui-textarea data-row-main label=${label} rows="3" auto-height placeholder=${this.#example(field.example)} .value=${row.main} ?readonly=${this.readonly} @input=${typed}></uui-textarea>`
                : html`<uui-input data-row-main label=${label} placeholder=${this.#example(field.example)} .value=${row.main} ?error=${this.#wrong && !!row.detail.trim() && !row.main.trim()} ?readonly=${this.readonly} @input=${typed}></uui-input>`}
              ${field.detail
                ? html`${index ? nothing : html`<span class="help">${this.#term(field.detail)}</span>`}<uui-input
                    label=${this.#term(field.detail)}
                    placeholder=${this.#example(field.detailExample)}
                    .value=${row.detail}
                    ?readonly=${this.readonly}
                    @input=${(e: Event) => change({ detail: (e.target as HTMLInputElement).value })}
                  ></uui-input>`
                : nothing}
            </div>
            ${this.readonly || !rows.length
              ? nothing
              : html`<uui-button
                  compact
                  look="secondary"
                  label=${this.localize.term("contentStudio_bpRemoveNamed", row.main || label)}
                  @click=${() => this.#change(store(rows.filter((_, i) => i !== index)))}
                  ><uui-icon name="icon-trash"></uui-icon
                ></uui-button>`}
          </li>`;
        })}
      </ul>
      ${this.readonly || !isFilled(rows.at(-1)?.main)
        ? nothing
        : html`<uui-button
            look="placeholder"
            label=${this.#term("bpAddAnother")}
            @click=${() => {
              this.#focusRow = rows.length;
              this.#change(store([...rows, { main: "", detail: "" }]));
            }}
          ></uui-button>`}`;
  }

  #renderColours(field: ProfileField) {
    const colours = this.#list<string>();
    return html`<ul class="colours">
      ${colours.map(
        (colour, index) => html`<li>
          <input
            type="color"
            aria-label=${`${this.#term(field.label)} ${index + 1}`}
            .value=${normaliseColour(colour) ?? "#000000"}
            ?disabled=${this.readonly}
            @change=${(e: Event) => this.#change(colours.map((c, i) => (i === index ? (e.target as HTMLInputElement).value : c)))}
          />
          <uui-input
            label=${this.localize.term("contentStudio_bpColourCode", index + 1)}
            .value=${colour}
            ?readonly=${this.readonly}
            @change=${(e: Event) => {
              const input = e.target as HTMLInputElement;
              const next = normaliseColour(input.value);
              if (next) this.#change(colours.map((c, i) => (i === index ? next : c)));
              else {
                input.value = colour;
                this._problem = this.#term("bpColourInvalid");
              }
            }}
          ></uui-input>
          ${this.readonly
            ? nothing
            : html`<uui-button
                compact
                look="secondary"
                label=${this.localize.term("contentStudio_bpRemoveNamed", colour)}
                @click=${() => this.#change(colours.filter((_, i) => i !== index))}
                ><uui-icon name="icon-trash"></uui-icon
              ></uui-button>`}
        </li>`,
      )}
      ${this.readonly
        ? colours.length
          ? nothing
          : html`<li class="none">${this.#term("bpNothing")}</li>`
        : html`<li>
            <uui-button
              look="placeholder"
              label=${this.#term("bpAddColour")}
              @click=${() => this.#change([...colours, "#3544b1"])}
            ></uui-button>
          </li>`}
    </ul>`;
  }

  #renderLogos() {
    return html`<umb-input-media
      .selection=${this.#list<string>()}
      ?readonly=${this.readonly}
      @change=${(e: Event) => this.#change([...(e.target as UmbInputMediaElement).selection])}
    ></umb-input-media>`;
  }

  #renderIdeas(field: ProfileField) {
    const ideas = this.#term(field.ideas).split("|").filter(Boolean);
    const words = field.kind === "words" ? this.#list<string>().map((w) => w.toLocaleLowerCase()) : [];
    const left = ideas.filter((idea) => (field.kind === "words" ? !words.includes(idea.toLocaleLowerCase()) : idea !== this.value));
    if (!left.length) return nothing;
    return html`<div class="ideas">
      <span class="ideas-title">${this.#term("bpIdeas")}</span>
      ${left.map(
        (idea) => html`<button
          type="button"
          @click=${() => this.#change(field.kind === "words" ? addWords(this.#list<string>(), idea) : idea)}
        >
          ${idea}
        </button>`,
      )}
    </div>`;
  }

  static override styles = css`
    :host {
      display: block;
      container-type: inline-size;
    }

    .field {
      display: grid;
      grid-template-columns: minmax(12rem, 18rem) minmax(0, 1fr);
      gap: var(--uui-size-space-3) var(--uui-size-space-6);
      padding: var(--uui-size-space-5) 0;
    }

    @container (max-width: 44rem) {
      .field {
        grid-template-columns: minmax(0, 1fr);
      }
    }

    .question {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
    }

    .label {
      font-weight: 700;
    }

    .help,
    .none,
    .ideas-title {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      line-height: 1.5;
    }

    .none {
      margin: 0;
    }

    .tag {
      display: inline-block;
      margin-left: var(--uui-size-space-1);
      padding: 0 var(--uui-size-space-2);
      border-radius: 1rem;
      background: var(--uui-color-surface-emphasis, #edecf5);
      color: var(--uui-color-interactive);
      font-size: 11px;
      font-weight: 600;
      line-height: 18px;
      vertical-align: middle;
      white-space: nowrap;
    }

    .answer {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
      min-width: 0;
    }

    uui-input,
    uui-textarea {
      width: 100%;
    }

    ul {
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .words {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .words li {
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      padding: 2px var(--uui-size-space-3);
      border-radius: 1rem;
      background: var(--uui-color-surface-emphasis, #edecf5);
      overflow-wrap: anywhere;
    }

    .words button {
      display: inline-flex;
      padding: 4px;
      border: 0;
      background: none;
      color: inherit;
      font-size: 10px;
      cursor: pointer;
    }

    .add {
      display: flex;
      gap: var(--uui-size-space-2);
    }

    .add uui-input {
      flex: 1;
    }

    .rows {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .rows li {
      display: flex;
      align-items: flex-start;
      gap: var(--uui-size-space-2);
    }

    .row-boxes {
      display: flex;
      flex: 1;
      flex-direction: column;
      gap: var(--uui-size-space-2);
      min-width: 0;
    }

    .colours {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3) var(--uui-size-space-5);
    }

    .colours li {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
    }

    .colours uui-input {
      width: 7rem;
    }

    input[type="color"] {
      width: 2.5rem;
      height: 2.25rem;
      padding: 2px;
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      cursor: pointer;
    }

    .ideas {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-2);
    }

    .ideas button {
      padding: 2px var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: 1rem;
      background: var(--uui-color-surface);
      color: var(--uui-color-interactive);
      font: inherit;
      font-size: var(--uui-type-small-size);
      cursor: pointer;
    }

    .ideas button:hover {
      border-color: var(--uui-color-interactive);
    }

    button:focus-visible,
    input:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: 1px;
    }

    .problem {
      display: flex;
      align-items: flex-start;
      gap: var(--uui-size-space-2);
      margin: 0;
      font-size: var(--uui-type-small-size);
      line-height: 1.5;
    }

    .problem uui-icon {
      flex: none;
      margin-top: 2px;
    }

    .problem.error {
      color: var(--uui-color-danger);
    }

    .problem.missing uui-icon {
      color: var(--uui-color-warning-standalone, #a17700);
    }

    details {
      margin-top: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      line-height: 1.5;
    }

    summary {
      width: fit-content;
      color: var(--uui-color-interactive);
      cursor: pointer;
    }

    summary:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: 2px;
    }

    details li {
      margin-top: var(--uui-size-space-2);
      padding-left: var(--uui-size-space-3);
      border-left: 2px solid var(--uui-color-border);
      overflow-wrap: anywhere;
    }

    details strong {
      display: block;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-profile-field": ContentStudioProfileFieldElement;
  }
}
