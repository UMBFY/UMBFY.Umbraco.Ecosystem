import { html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";

/**
 * UMBFY Default-On Toggle (V1 issue #435): a switch whose *stored nothing* means on.
 *
 * `showIntro` was added to blocks that had always shown their intro, so an empty value has to keep meaning
 * "show" — the renderer reads it that way. Umbraco's own toggle renders `?checked=${this.value}`, so on those
 * blocks the editor showed the switch off while the site showed the intro, and the first click appeared to do
 * nothing (it stored `true`, which was already the behaviour). The data type's `default` does not help: it is a
 * preset for new content, not a fallback for an empty value.
 *
 * This UI shows an empty value as on and writes an explicit `true` or `false` on every change, so what the
 * editor sees and what the page renders agree, on old content and new alike.
 */
/**
 * What the switch shows for a stored value: nothing stored counts as on.
 * Exported so the rule can be tested without the backoffice runtime.
 */
export function showsAsOn(value: boolean | null | undefined): boolean {
  return value ?? true;
}

@customElement("umbfy-sk-default-on-toggle")
export class UmbfySkDefaultOnToggleElement extends UmbLitElement {
  @property({ type: String })
  public name?: string;

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  /** Undefined or null (never saved) counts as on. */
  @property({ type: Boolean })
  public value?: boolean;

  @property({ attribute: false })
  public config?: UmbPropertyEditorConfigCollection;

  get #checked(): boolean {
    return showsAsOn(this.value);
  }

  #onChange(event: Event) {
    this.value = (event.target as HTMLInputElement).checked;
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    return html`
      <umb-input-toggle
        .ariaLabel=${this.config?.getValueByAlias<string>("ariaLabel") ?? this.name ?? null}
        .labelOn=${this.config?.getValueByAlias<string>("labelOn") ?? ""}
        .labelOff=${this.config?.getValueByAlias<string>("labelOff") ?? ""}
        .showLabels=${Boolean(this.config?.getValueByAlias<boolean>("showLabels"))}
        ?checked=${this.#checked}
        ?readonly=${this.readonly}
        @change=${this.#onChange}>
      </umb-input-toggle>
    `;
  }
}

export default UmbfySkDefaultOnToggleElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-default-on-toggle": UmbfySkDefaultOnToggleElement;
  }
}
