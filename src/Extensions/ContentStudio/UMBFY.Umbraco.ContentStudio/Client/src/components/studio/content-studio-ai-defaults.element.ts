import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  AI_TASKS,
  fetchAiChoices,
  saveAiDefaults,
  type AiChoices,
  type AiModelChoice,
  type AiTask,
} from "../../api/content-studio-ai-models.api.js";
import { formatContentStudioValidationError } from "../../api/content-studio-http.js";
import { CONTENT_STUDIO_STUDIO_CONTEXT } from "../../context/content-studio-studio.context.js";
import { contentStudioSelectStyles } from "../../ui/select.js";
import { requestAuth } from "../requests/content-requests.shared.js";
import { changeOrder, choiceKey, groupByConnection, MAX_TASK_MODELS, modelName, modelsFor } from "./ai-model-choice.js";
import { DestinationRequestGate } from "./studio-destination.shared.js";
import "../plan/content-studio-plan.element.js";

const TASK_TERMS: Record<AiTask, string> = {
  page: "contentStudio_aiTaskPage",
  improve: "contentStudio_aiTaskImprove",
  translate: "contentStudio_aiTaskTranslate",
  picture: "contentStudio_aiTaskPicture",
};

/** For each kind of work on one website: the model it starts with, and what continues when that one reaches a limit. */
@customElement("umbfy-content-studio-ai-defaults")
export class ContentStudioAiDefaultsElement extends UmbLitElement {
  @state()
  private _site?: { key: string; name: string };

  @state()
  private _choices?: AiChoices;

  @state()
  private _tasks?: Record<AiTask, AiModelChoice[]>;

  @state()
  private _busy = false;

  @state()
  private _message?: { text: string; problem?: boolean };

  #auth = requestAuth(this);
  #gate = new DestinationRequestGate();

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.observe(ctx.snapshot, (snapshot) => {
        const key = snapshot.selectedSiteRootKey;
        const name = snapshot.websites.find((w) => w.key === key)?.name ?? "";
        if (key === this._site?.key && name === this._site?.name) return;
        const changed = key !== this._site?.key;
        this._site = key ? { key, name } : undefined;
        if (changed) void this.reload();
      });
    });
  }

  override disconnectedCallback() {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  /** Loads the models again. Choices that are not saved yet stay as they are on the same website. */
  async reload() {
    const site = this._site;
    const request = this.#gate.begin();
    this._message = undefined;
    if (!site) {
      this._choices = this._tasks = undefined;
      return;
    }
    try {
      const choices = await fetchAiChoices(site.key, this.#auth, request.signal);
      if (request.isCurrent()) this.#show(choices);
    } catch (error) {
      if (request.isCurrent()) this.#fail(error);
    }
  }

  #show(choices: AiChoices) {
    this._choices = choices;
    this._tasks = choices.tasks;
  }

  #fail(error: unknown) {
    const text = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    this._message = { text, problem: true };
  }

  #save = async () => {
    if (!this._site || !this._choices || !this._tasks) return;
    const request = this.#gate.begin();
    this._busy = true;
    this._message = undefined;
    try {
      const saved = await saveAiDefaults(
        { siteRootKey: this._site.key, tasks: this._tasks, expectedRevision: this._choices.revision },
        this.#auth,
        request.signal,
      );
      if (!request.isCurrent()) return;
      this.#show(saved);
      this._message = { text: this.localize.term("contentStudio_aiDefaultsSaved") };
    } catch (error) {
      if (request.isCurrent()) this.#fail(error);
    } finally {
      this._busy = false;
    }
  };

  #pick(task: AiTask, position: number, key: string) {
    if (!this._tasks || !this._choices) return;
    const [connectionId, ...model] = key.split("|");
    const picked = key ? { connectionId, modelId: model.join("|") } : undefined;
    this._message = undefined;
    this._tasks = {
      ...this._tasks,
      [task]: changeOrder(this._tasks[task], this._choices.defaults[task], position, picked),
    };
  }

  #renderSelect(task: AiTask, position: number) {
    const order = this._tasks![task];
    const models = modelsFor(this._choices, task).filter((m) => m.shared);
    const current = order[position];
    const key = current ? choiceKey(current) : "";
    const automatic = models.find((m) => choiceKey(m) === choiceKey(this._choices!.defaults[task] ?? m));
    const used = order.length || !automatic ? order : [automatic];
    const taken = new Set(used.filter((_, i) => i !== position).map(choiceKey));
    const known = models.some((m) => choiceKey(m) === key);
    const empty =
      position === 0
        ? this.localize.term("contentStudio_aiDefaultAutomatic", automatic ? modelName(automatic) : "")
        : this.localize.term(position === 1 ? "contentStudio_aiFallbackNone" : "contentStudio_aiFallbackNoMore");
    const label = `${this.localize.term(TASK_TERMS[task])}: ${this.localize.term(position === 0 ? "contentStudio_aiModel" : "contentStudio_aiFallback")}`;
    return html`<select
      aria-label=${position > 1 ? `${label} ${position}` : label}
      data-testid=${`cs-ai-default-${task}-${position}`}
      ?disabled=${this._busy}
      @change=${(e: Event) => this.#pick(task, position, (e.target as HTMLSelectElement).value)}
    >
      <option value="" .selected=${!key}>${empty}</option>
      ${key && !known
        ? html`<option value=${key} .selected=${true}>
            ${this.localize.term("contentStudio_aiDefaultGone", current.modelId)}
          </option>`
        : nothing}
      ${groupByConnection(position === 0 ? models : models.filter((m) => !taken.has(choiceKey(m)))).map(
        (group) => html`<optgroup label=${group.name}>
          ${group.models.map(
            (m) => html`<option value=${choiceKey(m)} .selected=${choiceKey(m) === key}>${modelName(m)}</option>`,
          )}
        </optgroup>`,
      )}
    </select>`;
  }

  #renderTask(task: AiTask) {
    const models = modelsFor(this._choices, task).filter((m) => m.shared);
    const order = this._tasks![task];
    if (!models.length && !order.length)
      return html`<tr>
        <th scope="row">${this.localize.term(TASK_TERMS[task])}</th>
        <td colspan="2" class="muted">
          ${this.localize.term(task === "picture" ? "contentStudio_aiDefaultNoPictures" : "contentStudio_aiDefaultNoModels")}
        </td>
      </tr>`;
    // One more place than what is chosen, as long as there is another model to choose.
    const places = Math.min(Math.max(order.length, 1) + 1, MAX_TASK_MODELS, Math.max(models.length, order.length));
    return html`<tr>
      <th scope="row">${this.localize.term(TASK_TERMS[task])}</th>
      <td>${this.#renderSelect(task, 0)}</td>
      <td>
        ${places > 1
          ? Array.from({ length: places - 1 }, (_, i) => this.#renderSelect(task, i + 1))
          : html`<span class="muted">${this.localize.term("contentStudio_aiFallbackOnlyOne")}</span>`}
      </td>
    </tr>`;
  }

  override render() {
    const site = this._site;
    if (!site) return nothing;
    const changed = JSON.stringify(this._tasks) !== JSON.stringify(this._choices?.tasks);
    return html`<uui-box
      headline=${this.localize.term("contentStudio_aiDefaultsTitle", site.name)}
      data-testid="cs-ai-defaults"
    >
      ${this._choices?.options.length
        ? html`<p class="muted">${this.localize.term("contentStudio_aiDefaultsIntro")}</p>
            <umbfy-content-studio-plan topic="routing"></umbfy-content-studio-plan>
            <table>
              <thead>
                <tr>
                  <th scope="col">${this.localize.term("contentStudio_aiDefaultsWork")}</th>
                  <th scope="col">${this.localize.term("contentStudio_aiModel")}</th>
                  <th scope="col">${this.localize.term("contentStudio_aiFallback")}</th>
                </tr>
              </thead>
              <tbody>
                ${AI_TASKS.map((task) => this.#renderTask(task))}
              </tbody>
            </table>
            <div class="save">
              <uui-button
                look="primary"
                color="positive"
                data-testid="cs-ai-defaults-save"
                label=${this.localize.term("contentStudio_aiDefaultsSave")}
                ?disabled=${!changed || this._busy}
                .state=${this._busy ? "waiting" : undefined}
                @click=${this.#save}
              ></uui-button>
              ${this.#renderMessage()}
            </div>`
        : html`${this._choices
            ? html`<p role="status">${this.localize.term("contentStudio_aiDefaultsNone")}</p>`
            : nothing}
          ${this.#renderMessage()}`}
    </uui-box>`;
  }

  #renderMessage() {
    const message = this._message;
    if (!message) return nothing;
    return html`<span role=${message.problem ? "alert" : "status"} class=${message.problem ? "problem" : "ok"}
      >${message.text}</span
    >`;
  }

  static override styles = [
    UmbTextStyles,
    contentStudioSelectStyles,
    css`
      p {
        margin: 0 0 var(--uui-size-space-4);
      }
      table {
        border-collapse: collapse;
        width: 100%;
      }
      th,
      td {
        border-bottom: 1px solid var(--uui-color-divider-standalone);
        padding: var(--uui-size-space-4) var(--uui-size-space-4) var(--uui-size-space-4) 0;
        text-align: left;
        vertical-align: top;
      }
      thead th {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        padding-top: 0;
      }
      th[scope="row"] {
        line-height: 40px;
        white-space: nowrap;
        width: 11rem;
      }
      td {
        width: 40%;
      }
      td select + select {
        margin-top: var(--uui-size-space-2);
      }
      .save {
        align-items: center;
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4);
        margin-top: var(--uui-size-space-5);
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .ok {
        color: var(--uui-color-positive-standalone, var(--uui-color-positive));
      }
      .problem {
        color: var(--uui-color-danger-standalone, var(--uui-color-danger));
      }
      @media (max-width: 800px) {
        thead {
          display: none;
        }
        tr,
        th[scope="row"],
        td {
          display: block;
          width: auto;
        }
        th[scope="row"],
        td:not(:last-child) {
          border-bottom: 0;
          padding-bottom: 0;
        }
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-defaults": ContentStudioAiDefaultsElement;
  }
}
