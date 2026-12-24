import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { AiJobModel, AiModelChoice } from "../../api/content-studio-ai-models.api.js";
import { contentStudioSelectStyles } from "../../ui/select.js";
import { choiceKey, continuesWith, groupByConnection, modelName, namesWithHost } from "./ai-model-choice.js";

/**
 * The one question about AI in every form: which model does this job. It is not shown when there is nothing to choose.
 * Says below which model continues when a limit is reached, because the text then goes to that service too.
 */
@customElement("umbfy-content-studio-ai-model-select")
export class ContentStudioAiModelSelectElement extends UmbLitElement {
  @property({ attribute: false })
  models: AiJobModel[] = [];

  @property({ attribute: false })
  value?: AiModelChoice;

  /** What an administrator set for this work. */
  @property({ attribute: false })
  order: AiModelChoice[] = [];

  @property()
  label = "";

  @property({ type: Boolean })
  disabled = false;

  protected override willUpdate() {
    this.toggleAttribute("hidden", this.models.length < 2);
  }

  #pick(key: string) {
    const model = this.models.find((m) => choiceKey(m) === key);
    if (model) this.dispatchEvent(new CustomEvent<AiJobModel>("umbfy-ai-model-change", { detail: model }));
  }

  override render() {
    if (this.models.length < 2) return nothing;
    const label = this.label || this.localize.term("contentStudio_aiModel");
    const chosen = this.value ? choiceKey(this.value) : "";
    const groups = groupByConnection(this.models);
    const next = continuesWith(this.models, this.order, this.value);
    return html`<label for="model">${label}</label>
      <select
        id="model"
        data-testid="cs-ai-model"
        ?disabled=${this.disabled}
        @change=${(e: Event) => this.#pick((e.target as HTMLSelectElement).value)}
      >
        ${groups.map(
          (group) => html`<optgroup label=${group.name}>
            ${group.models.map(
              (m) => html`<option value=${choiceKey(m)} .selected=${choiceKey(m) === chosen}>
                ${groups.length > 1 ? modelName(m) : m.modelId || group.name}
              </option>`,
            )}
          </optgroup>`,
        )}
      </select>
      ${next.length
        ? html`<small data-testid="cs-ai-model-next"
            >${this.localize.term("contentStudio_aiModelContinues", namesWithHost(next))}</small
          >`
        : nothing}`;
  }

  static override styles = [
    contentStudioSelectStyles,
    css`
      :host {
        display: grid;
        gap: var(--uui-size-space-1);
      }
      :host([hidden]) {
        display: none;
      }
      label {
        font-weight: 700;
      }
      small {
        color: var(--uui-color-text-alt);
        overflow-wrap: anywhere;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-model-select": ContentStudioAiModelSelectElement;
  }
}
