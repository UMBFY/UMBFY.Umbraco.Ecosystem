import { html, nothing } from "@umbraco-cms/backoffice/external/lit";
import type { FormDefinition, FormField } from "../api/inqivo-forms.js";

function previewField(field: FormField) {
  const id = "inqivo-preview-" + field.id;
  const label = field.label.trim() || "Untitled field";
  const help = field.helpText ? html`<small id=${id + "-help"}>${field.helpText}</small>` : nothing;
  const required = field.required ? html`<span aria-label="required"> *</span>` : nothing;
  const description = field.helpText ? id + "-help" : "";
  switch (field.kind) {
    case "checkbox":
    case "consent":
      return html`<div class="preview-field" data-testid="preview-field"><label class="check"><input type="checkbox" disabled aria-describedby=${description}> ${label}${required}</label>${help}</div>`;
    case "radio":
    case "checkboxes":
      return html`<fieldset class="preview-field" data-testid="preview-field"><legend>${label}${required}</legend>
        ${field.options.map(option => html`<label class="check"><input type=${field.kind === "radio" ? "radio" : "checkbox"} disabled name=${id}> ${option.label}</label>`)}
        ${help}
      </fieldset>`;
    case "select":
      return html`<div class="preview-field" data-testid="preview-field"><label for=${id}>${label}${required}</label>
        <select id=${id} disabled aria-describedby=${description}><option>Choose an option</option>${field.options.map(option => html`<option>${option.label}</option>`)}</select>${help}</div>`;
    case "longText":
      return html`<div class="preview-field" data-testid="preview-field"><label for=${id}>${label}${required}</label><textarea rows="3" id=${id} disabled aria-describedby=${description}></textarea>${help}</div>`;
    default: {
      const type = field.kind === "email" ? "email" : field.kind === "telephone" ? "tel" : field.kind === "number" ? "number" : field.kind === "date" ? "date" : "text";
      return html`<div class="preview-field" data-testid="preview-field"><label for=${id}>${label}${required}</label>
        <input id=${id} type=${type} disabled aria-describedby=${description}>${help}</div>`;
    }
  }
}

/** Design-only preview: no form, action, request, visitor data or persisted values. */
export function renderFormPreview(displayName: string, definition: FormDefinition) {
  return html`<section class="preview" data-testid="inqivo-form-preview" aria-label="Form preview">
    <div class="preview-head"><h2>${displayName || "Untitled form"}</h2><p class="muted">Design preview only. No submissions are collected.</p></div>
    ${definition.fields.length ? definition.fields.map(previewField) : html`<p class="muted">Add fields to preview your form.</p>`}
    <button class="primary" type="button" disabled>${definition.submitLabel || "Submit"}</button>
    <div class="success-preview"><strong>Success message</strong><p>${definition.successMessage}</p></div>
  </section>`;
}
