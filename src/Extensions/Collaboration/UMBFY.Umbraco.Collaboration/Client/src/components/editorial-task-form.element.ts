import { css, html, nothing, customElement, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion } from "../services/discussions-api.js";
import type { EditorialTask } from "../services/editorial-task.model.js";
import "./discussion-mention-picker.element.js";
import type { DiscussionMention } from "./discussion-mention-picker.element.js";

@customElement("umbfy-editorial-task-form")
export class EditorialTaskFormElement extends UmbLitElement {
  @property({ type: String }) path = "";
  @property({ type: String }) threadKey = "";
  @property({ type: Number }) version = 0;
  @property({ attribute: false }) task?: EditorialTask;
  @state() private _title = "";
  @state() private _body = "";
  @state() private _priority = "normal";
  @state() private _due = "";
  @state() private _selected: DiscussionMention[] = [];
  @state() private _saving = false;
  @state() private _error = "";
  #generation = 0;
  #initialVersion = 0;

  protected override willUpdate(changed: PropertyValues): void {
    if (changed.has("path") || changed.has("threadKey")) {
      ++this.#generation;
      this.#initialVersion = this.version;
      this._title = this.task?.title ?? "";
      this._body = "";
      this._priority = this.task?.priority ?? "normal";
      this._due = this.task?.dueDate ?? "";
      this._selected = [];
      this._error = "";
      this._saving = false;
    }
  }
  override disconnectedCallback(): void { ++this.#generation; super.disconnectedCallback(); }

  async #save(): Promise<void> {
    if (!this.path || !this._title.trim() || (!this.task && (!this._body.trim() || !this._selected.length)) || this._saving) return;
    this._saving = true;
    this._error = "";
    const generation = this.#generation;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth || generation !== this.#generation) return;
      await requestDiscussion(await auth.getOpenApiConfiguration(),
        this.path + (this.task ? "/" + this.threadKey + "/task" : "/tasks"), this.task ? "PUT" : "POST", {
          title: this._title.trim(), priority: this._priority, dueDate: this._due || null,
          assigneeKey: this._selected[0]?.key ?? null,
          ...(this.task ? { version: this.#initialVersion } : { body: this._body.trim() }),
        });
      if (generation === this.#generation) this.dispatchEvent(new CustomEvent("task-saved", { bubbles: true, composed: true }));
    } catch {
      if (generation === this.#generation) this._error = "Task could not be saved. Check the assignee, access and latest version.";
    } finally { if (generation === this.#generation) this._saving = false; }
  }

  override render() {
    return html`<div class="form" aria-label=${this.task ? "Edit task details" : "New editorial task"}>
      <label>Title<uui-input label="Task title" maxlength="160" .value=${this._title} ?disabled=${this._saving}
        @input=${(e: Event) => { this._title = (e.target as HTMLInputElement).value; }}></uui-input></label>
      ${this.task ? nothing : html`<label>Description<uui-textarea label="Task description" maxlength="4000" .value=${this._body}
        ?disabled=${this._saving} @input=${(e: Event) => { this._body = (e.target as HTMLInputElement).value; }}></uui-textarea></label>`}
      <div class="details">
        <label>Priority<select aria-label="Task priority" .value=${this._priority} ?disabled=${this._saving}
          @change=${(e: Event) => { this._priority = (e.target as HTMLSelectElement).value; }}>
          <option value="low">Low</option><option value="normal">Normal</option><option value="high">High</option>
        </select></label>
        <label>Due date<input type="date" aria-label="Task due date" .value=${this._due} ?disabled=${this._saving}
          @input=${(e: Event) => { this._due = (e.target as HTMLInputElement).value; }}></label>
      </div>
      ${this.task ? html`<div>Current assignee: <strong>${this.task.assigneeName}</strong></div>` : nothing}
      <umbfy-discussion-mention-picker .path=${this.path} .query=${this.threadKey ? "threadKey=" + encodeURIComponent(this.threadKey) : ""}
        .selected=${this._selected} assignment ?disabled=${this._saving}
        @mentions-change=${(e: CustomEvent<DiscussionMention[]>) => { this._selected = e.detail; }}></umbfy-discussion-mention-picker>
      ${this.task && this._selected.length ? html`<small>Reassigning resets this task to To do.</small>` : nothing}
      <div role="status">${this._error}</div>
      <div class="actions"><uui-button look="primary" label=${this.task ? "Save task details" : "Create task"}
        ?disabled=${this._saving || !this._title.trim() || (!this.task && (!this._body.trim() || !this._selected.length))}
        @click=${() => void this.#save()}>${this.task ? "Save task details" : "Create task"}</uui-button>
        <uui-button label="Cancel task form" ?disabled=${this._saving}
          @click=${() => this.dispatchEvent(new CustomEvent("task-form-cancel", { bubbles: true, composed: true }))}>Cancel</uui-button></div>
    </div>`;
  }
  static override styles = css`
    :host { display:block; }
    .form { display:grid; gap:10px; padding:12px; border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); }
    label { display:grid; gap:5px; font-weight:600; }
    uui-input, uui-textarea { width:100%; }
    .details { display:flex; gap:12px; flex-wrap:wrap; }
    .details label { flex:1; min-width:120px; }
    select, input[type=date] { font:inherit; padding:8px; color:var(--uui-color-text); background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:4px; min-width:0; }
    .actions { display:flex; gap:6px; flex-wrap:wrap; }
    small { color:var(--uui-color-text-alt); }
  `;
}
