import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { WorkflowAction, WorkflowBinding } from "../api/inqivo-workflows.js";
import { eligibleFields, validWorkflow, workflowActionName } from "../builder/workflow-builder.model.js";
import type { WorkflowActionModalData, WorkflowActionModalValue } from "./inqivo-workflow-action.modal.token.js";

@customElement("umbfy-inqivo-workflow-action-modal")
export class InqivoWorkflowActionModalElement extends UmbModalBaseElement<WorkflowActionModalData, WorkflowActionModalValue> {
  @state() private _alias = "";
  @state() private _bindings: WorkflowBinding[] = [];
  #id = "";
  #owner?: AbortSignal;
  #closed = false;
  readonly #ownerAbort = () => this.#cancel();

  override connectedCallback(): void {
    super.connectedCallback();
    this.#closed = false;
    const data = this.data;
    if (!data || data.ownerSignal.aborted) { this.#cancel(); return; }
    this.#owner = data.ownerSignal;
    this.#owner.addEventListener("abort", this.#ownerAbort, { once: true });
    this.#id = data.action?.id ?? crypto.randomUUID();
    this._alias = data.action?.providerAlias ?? data.providers[0]?.alias ?? "";
    this._bindings = structuredClone(data.action?.bindings ?? []);
  }

  override disconnectedCallback(): void {
    this.#closed = true;
    this.#owner?.removeEventListener("abort", this.#ownerAbort);
    this.#owner = undefined;
    this._bindings = [];
    this._alias = "";
    super.disconnectedCallback();
  }

  #cancel() {
    if (this.#closed) return;
    this.#closed = true;
    this._rejectModal();
  }
  #selectProvider(alias: string) {
    if (!this.data?.providers.some(provider => provider.alias === alias) || alias === this._alias) return;
    this._alias = alias;
    this._bindings = [];
  }
  #map(name: string, fieldId: string) {
    this._bindings = [...this._bindings.filter(binding => binding.name !== name), ...(fieldId ? [{ name, fieldId }] : [])];
  }
  #action(): WorkflowAction {
    const inputOrder = this.data?.providers.find(provider => provider.alias === this._alias)?.inputs ?? [];
    return { id: this.#id, providerAlias: this._alias, bindings: inputOrder.flatMap(input => {
      const binding = this._bindings.find(item => item.name === input.name);
      return binding ? [binding] : [];
    }) };
  }
  #save() {
    const data = this.data, action = this.#action();
    if (!data || this.#closed || data.ownerSignal.aborted || !validWorkflow([action], data.providers, data.fields)) return;
    this.#closed = true;
    this.value = { action };
    this._submitModal();
  }

  override render() {
    const data = this.data;
    const provider = data?.providers.find(item => item.alias === this._alias);
    const valid = !!data && validWorkflow([this.#action()], data.providers, data.fields);
    return html`<umb-body-layout headline=${data?.action ? "Edit workflow action" : "Add workflow action"}>
      <div class="content" data-testid="inqivo-workflow-action-sidebar">
        <p class="muted">${this._alias === "notification-email" ? "Recipients are configured by the host for this site. No submission values are included." : this._alias === "confirmation-email" ? "Map the recipient to a published Email field. The optional name mapping is reserved; the message uses fixed text." : this._alias === "create-lead" ? "Create a source-owned contact and lead from mapped name, email and telephone when host automation is enabled. Message mapping is reserved and not copied." : this._alias === "webhook" ? "Send a signed metadata-only notification to the host-configured HTTPS endpoint. No submission values are sent; no field mapping is required." : "Configure field mappings for this action. This action has no executable provider."}</p>
        <label for="inqivo-action-type">Action type</label>
        <select id="inqivo-action-type" aria-label="Action type" .value=${this._alias}
          ?disabled=${!!data?.action} @change=${(event: Event) => this.#selectProvider((event.target as HTMLSelectElement).value)}>
          ${data?.providers.map(item => html`<option value=${item.alias} ?selected=${item.alias === this._alias}>${workflowActionName(item.alias)}</option>`)}
        </select>
        ${provider ? html`${provider.inputs.length ? html`<h3>Field mappings</h3>` : nothing}
          ${provider.inputs.map(input => {
            const fields = eligibleFields(input, data?.fields ?? []);
            const selected = this._bindings.find(binding => binding.name === input.name)?.fieldId ?? "";
            return html`<div class="mapping">
              <label for=${"mapping-" + input.name}>${input.name.replaceAll("-", " ")} ${input.required ? html`<span aria-hidden="true">*</span>` : nothing}</label>
              <select id=${"mapping-" + input.name} aria-label=${"Map " + input.name} .value=${selected}
                ?required=${input.required} @change=${(event: Event) => this.#map(input.name, (event.target as HTMLSelectElement).value)}>
                <option value="" ?selected=${!selected}>${input.required ? "Choose a field" : "Not mapped"}</option>
                ${fields.map(field => html`<option value=${field.id} ?selected=${field.id === selected}>${field.label} (${field.kind})</option>`)}
              </select>
              ${input.required && fields.length === 0 ? html`<p role="status" class="muted">No compatible field in the published form. Publish a compatible field first.</p>` : nothing}
            </div>`;
          })}` : html`<p>No action types are available.</p>`}
      </div>
      <uui-button slot="actions" label="Cancel action" look="secondary" @click=${() => this.#cancel()}>Cancel</uui-button>
      <uui-button slot="actions" label="Apply action" look="primary" color="positive" ?disabled=${!valid || this.#closed} @click=${() => this.#save()}>Apply action</uui-button>
    </umb-body-layout>`;
  }

  static override styles = [UmbTextStyles, css`
    .content { display: grid; gap: var(--uui-size-space-4); padding: var(--uui-size-layout-1); }
    .mapping { display: grid; gap: var(--uui-size-space-2); }
    label { font-weight: 600; text-transform: capitalize; }
    select { width: 100%; box-sizing: border-box; font: inherit; padding: 10px; color: var(--uui-color-text); background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 3px; }
    select:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .muted { color: var(--uui-color-text-alt); margin: 0; }
    h3 { margin: var(--uui-size-space-2) 0 0; }
  `];
}

declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-workflow-action-modal": InqivoWorkflowActionModalElement } }
export default InqivoWorkflowActionModalElement;
export { InqivoWorkflowActionModalElement as element };
