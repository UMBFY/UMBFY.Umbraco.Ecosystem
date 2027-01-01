import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement, umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoSubmissionsApi, type SubmissionSummary } from "../api/inqivo-submissions.js";
import { InqivoLeadsApi, leadError, leadStatuses, statusLabel, type LeadCapabilities, type ContactDetail, type ContactSummary, type LeadRecord, type LeadActivity, type LeadSubmission, type LeadStatus, type LeadWork, type LeadNote } from "../api/inqivo-leads.js";
import type { LeadRecordModalData, LeadRecordModalValue } from "./inqivo-lead-record.modal.token.js";

import { INQIVO_LEAD_ASSIGNEE_MODAL } from "./inqivo-lead-assignee.modal.token.js";

const SIZE = 20;
const activityLabel = (activity: LeadActivity) => ({
  workflowCreated: "Lead created by workflow", created: "Lead created", statusChanged: "Status changed to " + statusLabel(activity.currentStatus),
  assignmentChanged: "Assignee changed", followUpChanged: "Follow-up date changed",
  noteAdded: "Internal note added", noteRemoved: "Internal note deleted",
})[activity.kind] ?? "Lead activity";
const date = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

@customElement("umbfy-inqivo-lead-record-modal")
export class InqivoLeadRecordModalElement extends UmbModalBaseElement<LeadRecordModalData, LeadRecordModalValue> {
  @state() private _cap?: LeadCapabilities;
  @state() private _record?: ContactDetail | LeadRecord;
  @state() private _busy = true;
  @state() private _error = "";
  @state() private _name = "";
  @state() private _email = "";
  @state() private _phone = "";
  @state() private _status: LeadStatus = "new";
  @state() private _contactId = "";
  @state() private _contactLabel = "";
  @state() private _contactSearch = "";
  @state() private _contacts: ContactSummary[] = [];
  @state() private _contactPage = 1;
  @state() private _contactTotal = 0;
  @state() private _activity: LeadActivity[] = [];
  @state() private _activityPage = 1;
  @state() private _activityTotal = 0;
  @state() private _associated: LeadSubmission[] = [];
  @state() private _associatedPage = 1;
  @state() private _associatedTotal = 0;
  @state() private _candidates: SubmissionSummary[] = [];
  @state() private _candidatePage = 1;
  @state() private _candidateTotal = 0;
  @state() private _choosing = false;
  @state() private _work?: LeadWork;
  @state() private _due = "";
  @state() private _notes: LeadNote[] = [];
  @state() private _note = "";
  @state() private _notesPage = 1;
  @state() private _notesTotal = 0;
  #picker?: AbortController;
  #request?: AbortController;
  #owner?: AbortSignal;
  #closed = false;
  #ownerAbort = () => { this.#clear(); if (this.isConnected && !this.#closed) { this.#closed = true; this._rejectModal(); } };

  override connectedCallback(): void {
    super.connectedCallback();
    this.#closed = false;
    this.#owner = this.data?.ownerSignal;
    if (this.#owner?.aborted) { this.#ownerAbort(); return; }
    this.#owner?.addEventListener("abort", this.#ownerAbort, { once: true });
    void this.#load();
  }
  override disconnectedCallback(): void {
    this.#closed = true; this.#owner?.removeEventListener("abort", this.#ownerAbort); this.#owner = undefined;
    this.#clear(); super.disconnectedCallback();
  }
  #clear() {
    this.#request?.abort(); this.#request = undefined; this._cap = undefined; this._record = undefined;
    this._name = ""; this._email = ""; this._phone = ""; this._contactId = ""; this._contactLabel = "";
    this._contactSearch = ""; this._contacts = []; this._contactTotal = 0; this._activity = []; this._activityTotal = 0;
    this._associated = []; this._associatedTotal = 0; this._candidates = []; this._candidateTotal = 0;
    this.#picker?.abort(); this.#picker = undefined;
    this._work = undefined; this._due = ""; this._notes = []; this._note = ""; this._notesTotal = 0; this._notesPage = 1;
    this._choosing = false; this._error = ""; this._busy = false;
  }
  #current(request: AbortController) {
    return this.isConnected && !this.#closed && !this.#owner?.aborted && this.#request === request && !request.signal.aborted;
  }
  #close() {
    if (this.#closed) return;
    this.#closed = true; this.#clear(); this.value = { refresh: true }; this._submitModal();
  }
  async #run(operation: (api: InqivoLeadsApi, signal: AbortSignal, submissions: InqivoSubmissionsApi) => Promise<void>) {
    if (this.#closed || this.#owner?.aborted || this.#request) return;
    const request = new AbortController(); this.#request = request; this._busy = true; this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT); request.signal.throwIfAborted();
      if (!auth) throw new FormsError("unauthorized");
      const config = auth.getOpenApiConfiguration();
      await operation(new InqivoLeadsApi(config), request.signal, new InqivoSubmissionsApi(config));
    } catch (error) {
      if (!this.#current(request)) return;
      if (error instanceof FormsError && (error.kind === "unauthorized" || error.kind === "forbidden" || error.kind === "notFound")) {
        this.#clear(); this._error = leadError(error);
      } else this._error = leadError(error);
    } finally {
      if (this.#current(request)) { this.#request = undefined; this._busy = false; }
    }
  }
  #signalCurrent(signal: AbortSignal) { return !signal.aborted && !this.#closed && !this.#owner?.aborted && this.isConnected; }
  async #load() {
    const data = this.data;
    if (!data?.root || !data.kind) { this.#clear(); this._error = "No record selected."; return; }
    this.#clear();
    await this.#run(async (api, signal) => {
      const capabilities = await api.access(data.root, signal);
      if (!this.#signalCurrent(signal)) return;
      if (!capabilities.crmEnabled) { this._error = "An active Inqivo Pro licence is required to view CRM records."; return; }
      this._cap = capabilities;
      if (!data.id && !capabilities.canManage) throw new FormsError("forbidden");
      if (data.id) {
        const record = data.kind === "contacts" ? await api.contact(data.root, data.id, signal) : await api.lead(data.root, data.id, signal);
        if (!this.#signalCurrent(signal)) return;
        this._record = record; this._name = record.displayName;
        if ("email" in record) { this._email = record.email ?? ""; this._phone = record.phone ?? ""; }
        else {
          this._status = record.status; this._contactId = record.contactId ?? "";
          if (record.contactId) {
            const contact = await api.contact(data.root, record.contactId, signal);
            if (!this.#signalCurrent(signal)) return;
            this._contactLabel = contact.displayName;
          }
          await this.#readWork(api, signal);
          await this.#readNotes(api, signal, 1);
          await this.#readActivity(api, signal, 1);
          if (capabilities.canReadSubmissions) await this.#readAssociated(api, signal, 1);
        }
      }
      if (data.kind === "opportunities" && capabilities.canManage && !this._record?.sourceOwned) await this.#readContacts(api, signal, 1);
    });
  }
  async #readWork(api: InqivoLeadsApi, signal: AbortSignal) {
    const data = this.data;
    if (!data?.id) return;
    const work = await api.work(data.root, data.id, signal);
    if (this.#signalCurrent(signal)) { this._work = work; this._due = work.followUpDate ?? ""; }
  }
  async #readNotes(api: InqivoLeadsApi, signal: AbortSignal, page: number) {
    const data = this.data;
    if (!data?.id) return;
    const result = await api.notes(data.root, data.id, page, SIZE, signal);
    if (this.#signalCurrent(signal)) { this._notes = result.items; this._notesPage = page; this._notesTotal = result.total; }
  }
  #workDraft() { return this._due !== (this._work?.followUpDate ?? "") || !!this._note.trim(); }
  async #mutateWork(operation: (api: InqivoLeadsApi, root: string, record: LeadRecord, signal: AbortSignal) => Promise<LeadRecord | undefined>, clearNote = false) {
    const data = this.data, record = this._record;
    if (!data?.id || !record || !("status" in record) || this._busy || this.#dirty()) return;
    await this.#run(async (api, signal) => {
      const updated = await operation(api, data.root, record, signal);
      if (!this.#signalCurrent(signal)) return;
      if (!updated) { this.#close(); return; }
      this._record = updated;
      if (clearNote) this._note = "";
      await this.#readWork(api, signal);
      await this.#readNotes(api, signal, 1);
      await this.#readActivity(api, signal, 1);
    });
  }
  async #chooseAssignee() {
    const data = this.data;
    if (!data?.id || !this._cap?.canManage || this._busy || this.#dirty() || this.#workDraft() || this.#picker) return;
    const owner = new AbortController(); this.#picker = owner;
    try {
      const result = await umbOpenModal(this, INQIVO_LEAD_ASSIGNEE_MODAL, { data: { root: data.root, ownerSignal: owner.signal } });
      if (!result?.assignee || owner.signal.aborted || this.#closed) return;
      if (!await this.#confirm("Change assignee?", "Assign this lead to the selected eligible user.", "Assign")) return;
      await this.#mutateWork((api, root, record, signal) => api.assign(root, record.id, record.revision, result.assignee.key, signal));
    } catch { /* Cancelled. */ }
    finally { owner.abort(); if (this.#picker === owner) this.#picker = undefined; }
  }
  async #unassign() {
    if (!this._cap?.canManage || this._busy || this.#dirty() || this.#workDraft()) return;
    if (!await this.#confirm("Remove assignee?", "The lead will become unassigned.", "Unassign")) return;
    await this.#mutateWork((api, root, record, signal) => api.assign(root, record.id, record.revision, null, signal));
  }
  async #saveDue() {
    if (!this._cap?.canManage || this._busy || this.#dirty() || this._note.trim()) return;
    const due = this._due || null;
    if (!await this.#confirm(due ? "Save follow-up date?" : "Clear follow-up date?",
      "This changes the manual follow-up date only. No reminder will be scheduled.", due ? "Save date" : "Clear date")) return;
    await this.#mutateWork((api, root, record, signal) => api.followUp(root, record.id, record.revision, due, signal));
  }
  async #addNote() {
    const body = this._note.trim();
    if (!this._cap?.canManage || !body || this._busy || this.#dirty() || this._due !== (this._work?.followUpDate ?? "")) return;
    await this.#mutateWork((api, root, record, signal) => api.addNote(root, record.id, record.revision, body, signal), true);
  }
  async #eraseNote(noteId: string) {
    if (!this._cap?.canDelete || this._busy || this.#dirty() || this.#workDraft()) return;
    if (!await this.#confirm("Permanently delete note?", "The note text will be erased. Only a metadata-only deletion event remains.", "Delete note", true)) return;
    await this.#mutateWork((api, root, record, signal) => api.eraseNote(root, record.id, noteId, record.revision, signal));
  }
  async #readActivity(api: InqivoLeadsApi, signal: AbortSignal, page: number) {
    const data = this.data;
    if (!data?.id) return;
    const result = await api.activity(data.root, data.id, page, SIZE, signal);
    if (this.#signalCurrent(signal)) { this._activity = result.items; this._activityPage = page; this._activityTotal = result.total; }
  }
  async #readAssociated(api: InqivoLeadsApi, signal: AbortSignal, page: number) {
    const data = this.data;
    if (!data?.id) return;
    const result = await api.submissions(data.root, data.id, page, SIZE, signal);
    if (this.#signalCurrent(signal)) { this._associated = result.items; this._associatedPage = page; this._associatedTotal = result.total; }
  }
  async #readContacts(api: InqivoLeadsApi, signal: AbortSignal, page: number) {
    const data = this.data;
    if (!data) return;
    const result = await api.contacts(data.root, page, SIZE, this._contactSearch.trim(), signal);
    if (this.#signalCurrent(signal)) { this._contacts = result.items; this._contactPage = page; this._contactTotal = result.total; }
  }
  async #candidates(page: number) {
    const data = this.data;
    if (!data?.id || !this._cap?.canManage || !this._cap.canReadSubmissions) return;
    await this.#run(async (_api, signal, submissions) => {
      const result = await submissions.list(data.root, page, SIZE, { formId: "", from: "", before: "" }, signal);
      if (this.#signalCurrent(signal)) {
        this._choosing = true; this._candidates = result.items; this._candidatePage = page; this._candidateTotal = result.total;
      }
    });
  }
  #dirty() {
    const record = this._record;
    return record ? record.displayName !== this._name || ("email" in record
      ? (record.email ?? "") !== this._email || (record.phone ?? "") !== this._phone
      : (record.contactId ?? "") !== this._contactId || record.status !== this._status)
      : !!(this._name || this._email || this._phone || this._contactId);
  }
  async #confirm(headline: string, message: string, label: string, danger = false) {
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: { headline, content: html`<p>${message}</p>`, confirmLabel: label, cancelLabel: "Cancel", color: danger ? "danger" : "warning" },
      });
      return !this.#closed && !this.#owner?.aborted && this.isConnected;
    } catch { return false; }
  }
  async #cancel() {
    if (this._busy) return;
    if ((this.#dirty() || this.#workDraft()) && !await this.#confirm("Discard unsaved changes?", "Changes to this record will not be saved.", "Discard", true)) return;
    this.#close();
  }
  async #save() {
    const data = this.data, record = this._record;
    if (!data || !this._cap?.canManage || this._busy || this.#workDraft() || !this._name.trim() || (data.id && !record)) return;
    if (record && "status" in record && record.status !== this._status &&
        !await this.#confirm("Change lead status?", "The new status will be recorded in the lead activity timeline.", "Change status")) return;
    await this.#run(async (api, signal) => {
      if (data.kind === "contacts") {
        const email = this._email.trim() || null, phone = this._phone.trim() || null;
        if (record && "email" in record) await api.updateContact(data.root, record.id, record.updatedUtc, this._name, email, phone, signal);
        else await api.createContact(data.root, this._name, email, phone, signal);
      } else {
        const contact = this._contactId || null;
        if (record && "status" in record) await api.updateLead(data.root, record.id, record.revision, this._name, contact, this._status, signal);
        else await api.createLead(data.root, this._name, contact, signal);
      }
      if (this.#signalCurrent(signal)) this.#close();
    });
  }
  async #erase() {
    const data = this.data, record = this._record;
    if (!data?.id || !record || !this._cap?.canDelete || this._busy) return;
    const contact = "email" in record;
    if (!await this.#confirm(contact ? "Permanently delete contact?" : "Permanently delete lead?",
      contact ? "This removes the contact data. A linked lead must be deleted or detached first; workflow-owned relationships cannot be detached. Submissions are not deleted."
        : "This deletes the lead, its notes, assignment, follow-up, activity and associations. Its contact and original submissions are preserved. This cannot be undone.",
      "Permanently delete", true)) return;
    await this.#run(async (api, signal) => {
      if ("email" in record) await api.eraseContact(data.root, record.id, record.updatedUtc, signal);
      else await api.eraseLead(data.root, record.id, record.revision, signal);
      if (this.#signalCurrent(signal)) this.#close();
    });
  }
  async #associate(formId: string, submissionId: string, link: boolean) {
    const data = this.data;
    if (!data?.id || !this._cap?.canManage || !this._cap.canReadSubmissions || this._busy || this.#dirty()) return;
    if (!await this.#confirm(link ? "Associate submission?" : "Remove association?",
      link ? "Link this existing submission to the lead. Its submitted values will not be copied."
        : "Remove only this link. The original submission and consent evidence will remain.", link ? "Associate" : "Remove link", !link)) return;
    await this.#run(async (api, signal) => {
      await api.associate(data.root, data.id!, formId, submissionId, link, signal);
      await this.#readAssociated(api, signal, 1);
      if (this.#signalCurrent(signal)) { this._choosing = false; this._candidates = []; this._candidateTotal = 0; }
    });
  }
  #pager(page: number, total: number, next: (page: number) => void) {
    return total <= SIZE ? nothing : html`<div class="pager"><uui-button label="Previous" ?disabled=${this._busy || page <= 1} @click=${() => next(page - 1)}>Previous</uui-button>
      <span>Page ${page}</span><uui-button label="Next" ?disabled=${this._busy || page * SIZE >= total} @click=${() => next(page + 1)}>Next</uui-button></div>`;
  }
  #contactPicker() {
    const selected = this._contactId && !this._contacts.some(c => c.id === this._contactId);
    return html`<label for="contact-picker">Contact</label>
      <p class="muted">Workflow-generated contacts cannot be reused for another lead.</p>
      <div class="picker"><input aria-label="Search contacts" placeholder="Search by contact name" maxlength="200" .value=${this._contactSearch} @input=${(e: Event) => this._contactSearch = (e.target as HTMLInputElement).value}>
      <uui-button look="secondary" label="Search contacts" ?disabled=${this._busy} @click=${() => void this.#run((api, signal) => this.#readContacts(api, signal, 1))}>Search</uui-button></div>
      <select id="contact-picker" .value=${this._contactId} ?disabled=${this._busy} @change=${(e: Event) => {
        this._contactId = (e.target as HTMLSelectElement).value;
        this._contactLabel = this._contacts.find(c => c.id === this._contactId)?.displayName ?? "";
      }}>
        <option value="" ?selected=${!this._contactId}>No contact</option>
        ${selected ? html`<option value=${this._contactId} selected>${this._contactLabel}</option>` : nothing}
        ${this._contacts.map(c => html`<option value=${c.id} ?selected=${c.id === this._contactId}>${c.displayName}</option>`)}
      </select>
      ${this.#pager(this._contactPage, this._contactTotal, page => void this.#run((api, signal) => this.#readContacts(api, signal, page)))}
    `;
  }
  #renderFields(contact: boolean) {
    const editable = this._cap?.canManage === true && !this._busy && !this.#workDraft();
    return html`<uui-box headline=${contact ? "Contact details" : "Lead details"}><div class="fields">
      <label for="lead-name">Name</label><input id="lead-name" required maxlength="200" .value=${this._name} ?disabled=${!editable}
        @input=${(e: Event) => this._name = (e.target as HTMLInputElement).value}>
      ${contact ? html`<label for="lead-email">Email</label><input id="lead-email" type="email" maxlength="254" .value=${this._email} ?disabled=${!editable} @input=${(e: Event) => this._email = (e.target as HTMLInputElement).value}>
        <label for="lead-phone">Phone</label><input id="lead-phone" type="tel" maxlength="50" .value=${this._phone} ?disabled=${!editable} @input=${(e: Event) => this._phone = (e.target as HTMLInputElement).value}>`
        : html`<label for="lead-status">Status</label><select id="lead-status" .value=${this._status} ?disabled=${!editable || !this.data?.id}
          @change=${(e: Event) => this._status = (e.target as HTMLSelectElement).value as LeadStatus}>${leadStatuses.map(s => html`<option value=${s} ?selected=${s === this._status}>${statusLabel(s)}</option>`)}</select>
          ${this._cap?.canManage && !this._record?.sourceOwned ? this.#contactPicker() : html`<label>Contact</label><p>${this._contactLabel || "No contact"}</p>`}`}
      </div></uui-box>`;
  }
  #renderWork() {
    const work = this._work;
    if (!work) return nothing;
    const disabled = this._busy || this.#dirty();
    return html`<uui-box headline="Owner and follow-up"><div class="fields">
      <label>Assignee</label><p>${work.assigneeName ?? (work.hasAssignment ? "Unavailable assignee" : "Unassigned")}</p>
      ${this._cap?.canManage ? html`<div class="picker">
        <uui-button look="secondary" label="Select assignee" ?disabled=${disabled || this.#workDraft()} @click=${() => void this.#chooseAssignee()}>Select assignee</uui-button>
        ${work.hasAssignment ? html`<uui-button label="Unassign" ?disabled=${disabled || this.#workDraft()} @click=${() => void this.#unassign()}>Unassign</uui-button>` : nothing}
      </div>` : nothing}
      <label for="inqivo-follow-up">Follow-up date (UTC)</label>
      <input id="inqivo-follow-up" type="date" min="1900-01-01" max="9998-12-31" .value=${this._due} ?disabled=${disabled || !this._cap?.canManage || !!this._note.trim()}
        @input=${(e: Event) => this._due = (e.target as HTMLInputElement).value}>
      ${this._cap?.canManage ? html`<uui-button label="Save follow-up date" look="secondary" ?disabled=${disabled || !!this._note.trim() || this._due === (work.followUpDate ?? "")} @click=${() => void this.#saveDue()}>Save follow-up date</uui-button>` : nothing}
      <p class="muted">Manual follow-up only. No automated reminders.</p>
    </div></uui-box>
    <uui-box headline="Internal notes">
      ${this._notes.length ? html`<ul class="timeline">${this._notes.map(n => html`<li><div class="note"><span class="muted">${date.format(new Date(n.createdUtc))}</span><p>${n.body}</p></div>
        ${this._cap?.canDelete ? html`<uui-button label="Delete note" color="danger" look="secondary" ?disabled=${disabled || this.#workDraft()} @click=${() => void this.#eraseNote(n.id)}>Delete note</uui-button>` : nothing}</li>`)}</ul>` : html`<p class="muted">No internal notes.</p>`}
      ${this.#pager(this._notesPage, this._notesTotal, page => void this.#run((api, signal) => this.#readNotes(api, signal, page)))}
      ${this._cap?.canManage ? html`<div class="fields"><label for="inqivo-note">New note</label><textarea id="inqivo-note" maxlength="2000" rows="4" .value=${this._note}
        ?disabled=${disabled || this._due !== (work.followUpDate ?? "")} @input=${(e: Event) => this._note = (e.target as HTMLTextAreaElement).value}></textarea>
        <uui-button label="Add note" look="secondary" ?disabled=${disabled || !this._note.trim() || this._due !== (work.followUpDate ?? "")} @click=${() => void this.#addNote()}>Add note</uui-button></div>` : nothing}
    </uui-box>`;
  }
  #renderRelated() {
    return html`<uui-box headline="Activity">
      ${this._activity.length ? html`<ul class="timeline">${this._activity.map(a => html`<li><strong>${activityLabel(a)}</strong><span class="muted">${date.format(new Date(a.occurredUtc))}</span></li>`)}</ul>` : html`<p class="muted">No activity.</p>`}
      ${this.#pager(this._activityPage, this._activityTotal, page => void this.#run((api, signal) => this.#readActivity(api, signal, page)))}
    </uui-box>
    ${this._cap?.canReadSubmissions ? html`<uui-box headline="Associated submissions">
      ${this._associated.length ? html`<ul class="timeline">${this._associated.map(s => html`<li><div><strong>${s.formName}</strong><span class="muted">${date.format(new Date(s.acceptedUtc))}</span></div>
        ${this._cap?.canManage && !this._record?.sourceOwned ? html`<uui-button label="Remove association" look="secondary" ?disabled=${this._busy || this.#dirty()} @click=${() => void this.#associate(s.formId, s.submissionId, false)}>Remove link</uui-button>` : nothing}</li>`)}</ul>` : html`<p class="muted">No associated submissions.</p>`}
      ${this.#pager(this._associatedPage, this._associatedTotal, page => void this.#run((api, signal) => this.#readAssociated(api, signal, page)))}
      ${this._cap?.canManage && !this._record?.sourceOwned ? html`<uui-button label="Associate submission" look="secondary" ?disabled=${this._busy || this.#dirty()} @click=${() => void this.#candidates(1)}>Associate submission</uui-button>` : nothing}
      ${this._choosing ? html`<div class="candidate"><h3>Select existing submission</h3>
        ${this._candidates.length ? html`<ul class="timeline">${this._candidates.map(s => html`<li><div><strong>${s.formName}</strong><span class="muted">${date.format(new Date(s.acceptedUtc))} · ${s.id.slice(0, 8)}</span></div><uui-button label="Link submission" look="secondary" ?disabled=${this._busy || this.#dirty()} @click=${() => void this.#associate(s.formId, s.id, true)}>Link</uui-button></li>`)}</ul>` : html`<p>No submissions available.</p>`}
        ${this.#pager(this._candidatePage, this._candidateTotal, page => void this.#candidates(page))}
        <uui-button label="Cancel selection" ?disabled=${this._busy} @click=${() => { this._choosing = false; this._candidates = []; }}>Cancel</uui-button></div>` : nothing}
    </uui-box>` : nothing}`;
  }
  override render() {
    const contact = this.data?.kind === "contacts", existing = !!this.data?.id;
    const headline = existing ? (contact ? "Contact" : "Lead") : (contact ? "Create contact" : "Create lead");
    return html`<umb-body-layout headline=${headline}><div class="body" data-testid="inqivo-lead-record-sidebar" aria-busy=${this._busy}>
      ${this._busy ? html`<p role="status"><uui-loader></uui-loader> Working…</p>` : nothing}
      ${this._error ? html`<uui-box><p role="alert">${this._error}</p><uui-button label="Refresh" look="secondary" ?disabled=${this._busy} @click=${() => void this.#load()}>Refresh</uui-button></uui-box>` : nothing}
      ${this._record?.sourceOwned ? html`<uui-box><p>This record was generated by a submission workflow. Its original relationship is locked, and erasing the source submission also erases this record and its dependent CRM data.</p></uui-box>` : nothing}
      ${this._cap && (!existing || this._record) ? html`${this.#renderFields(contact)}${existing && !contact ? html`${this.#renderWork()}${this.#renderRelated()}` : nothing}` : nothing}
      </div>
      ${existing && this._cap?.canDelete && this._record ? html`<uui-button slot="actions" label="Delete record" color="danger" look="secondary" ?disabled=${this._busy || this.#workDraft()} @click=${() => void this.#erase()}>Delete</uui-button>` : nothing}
      <uui-button slot="actions" label="Close" look="secondary" ?disabled=${this._busy} @click=${() => void this.#cancel()}>Close</uui-button>
      ${this._cap?.canManage && (!existing || this._record) ? html`<uui-button slot="actions" label="Save" look="primary" color="positive" ?disabled=${this._busy || this.#workDraft() || !this._name.trim()} @click=${() => void this.#save()}>Save</uui-button>` : nothing}
    </umb-body-layout>`;
  }
  static override styles = [UmbTextStyles, css`
    :host { display:block; height:100%; }
    .body,.fields { display:grid; gap:var(--uui-size-space-4); }
    .fields { gap:var(--uui-size-space-2); } h3,p { margin:0; } label { font-weight:600; }
    input,select,textarea { padding:9px; width:100%; box-sizing:border-box; font:inherit; color:var(--uui-color-text); background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); }
    .picker,.pager { display:flex; align-items:center; gap:8px; } .picker input { flex:1; }
    .pager { justify-content:flex-end; margin:8px 0; } .muted { color:var(--uui-color-text-alt); font-size:var(--uui-type-small-size); display:block; }
    .timeline { list-style:none; padding:0; margin:0 0 12px; } .timeline li { display:flex; flex-wrap:wrap; justify-content:space-between; align-items:center; gap:6px; padding:10px 0; border-bottom:1px solid var(--uui-color-divider); overflow-wrap:anywhere; }
    .note { flex:1; min-width:0; } .note p { white-space:pre-wrap; overflow-wrap:anywhere; }
    .candidate { border-top:1px solid var(--uui-color-divider); margin-top:12px; padding-top:12px; }
  `];
}
declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-lead-record-modal": InqivoLeadRecordModalElement; } }
export { InqivoLeadRecordModalElement as element };
