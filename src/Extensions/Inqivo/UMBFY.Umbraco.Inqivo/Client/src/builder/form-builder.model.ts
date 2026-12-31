import type { FormDefinition, FormField, FormFieldKind, FormIssue, FormOption } from "../api/inqivo-forms.js";

export const FIELD_LIMIT = 100;
export const OPTION_LIMIT = 100;
export const LABEL_LIMIT = 200;
export const HELP_LIMIT = 1000;
export const DEFINITION_BYTE_LIMIT = 256 * 1024;

export const FIELD_TYPES: ReadonlyArray<{ kind: FormFieldKind; label: string; icon: string; group: "Inputs" | "Choices" }> = [
  { kind: "shortText", label: "Short text", icon: "icon-autofill", group: "Inputs" },
  { kind: "longText", label: "Long text", icon: "icon-notepad", group: "Inputs" },
  { kind: "email", label: "Email", icon: "icon-message", group: "Inputs" },
  { kind: "telephone", label: "Phone", icon: "icon-phone", group: "Inputs" },
  { kind: "number", label: "Number", icon: "icon-calculator", group: "Inputs" },
  { kind: "date", label: "Date", icon: "icon-calendar", group: "Inputs" },
  { kind: "checkbox", label: "Checkbox", icon: "icon-checkbox", group: "Choices" },
  { kind: "select", label: "Dropdown", icon: "icon-list", group: "Choices" },
  { kind: "radio", label: "Single choice", icon: "icon-radio-button", group: "Choices" },
  { kind: "checkboxes", label: "Multiple choices", icon: "icon-checkbox", group: "Choices" },
  { kind: "consent", label: "Consent", icon: "icon-lock", group: "Choices" },
];

export const isChoice = (kind: FormFieldKind): boolean => kind === "select" || kind === "radio" || kind === "checkboxes";
export const kindName = (kind: FormFieldKind): string => FIELD_TYPES.find(type => type.kind === kind)?.label ?? "Unknown field";
export const kindIcon = (kind: FormFieldKind): string => FIELD_TYPES.find(type => type.kind === kind)?.icon ?? "icon-document";

// Stable random UUIDs are independent of labels and work on localhost and hosts without randomUUID.
export function newId(): string {
  if (typeof crypto.randomUUID === "function") return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const value = Array.from(bytes, byte => byte.toString(16).padStart(2, "0")).join("");
  return `${value.slice(0, 8)}-${value.slice(8, 12)}-${value.slice(12, 16)}-${value.slice(16, 20)}-${value.slice(20)}`;
}

export function makeField(kind: FormFieldKind, id: () => string = newId): FormField {
  return {
    id: id(), kind, label: kindName(kind), required: kind === "consent", helpText: "",
    options: isChoice(kind) ? [{ id: id(), label: "Option 1" }] : [],
  };
}

export function insertField(fields: FormField[], field: FormField, beforeId?: string): FormField[] {
  if (fields.length >= FIELD_LIMIT || fields.some(item => item.id === field.id)) return fields;
  const index = beforeId ? fields.findIndex(item => item.id === beforeId) : fields.length;
  if (index < 0) return fields;
  return [...fields.slice(0, index), field, ...fields.slice(index)];
}

/** Insert the existing field before a target (or at the end); identity and options never change. */
export function moveField(fields: FormField[], id: string, beforeId?: string): FormField[] {
  const item = fields.find(field => field.id === id);
  if (!item || id === beforeId || (beforeId && !fields.some(field => field.id === beforeId))) return fields;
  const remaining = fields.filter(field => field.id !== id);
  const index = beforeId ? remaining.findIndex(field => field.id === beforeId) : remaining.length;
  return [...remaining.slice(0, index), item, ...remaining.slice(index)];
}

export function shiftField(fields: FormField[], id: string, delta: -1 | 1): FormField[] {
  const index = fields.findIndex(field => field.id === id);
  const target = index + delta;
  if (index < 0 || target < 0 || target >= fields.length) return fields;
  const next = [...fields];
  [next[index], next[target]] = [next[target], next[index]];
  return next;
}

export function updateField(fields: FormField[], id: string, patch: Partial<Pick<FormField, "label" | "required" | "helpText" | "options">>): FormField[] {
  // Construct the update explicitly: even a malformed caller cannot replace a stable ID or kind.
  return fields.map(field => field.id === id ? {
    ...field, label: patch.label ?? field.label, required: patch.required ?? field.required,
    helpText: patch.helpText ?? field.helpText, options: patch.options ?? field.options,
  } : field);
}

export function appendOption(options: FormOption[], id: () => string = newId): FormOption[] {
  if (options.length >= OPTION_LIMIT) return options;
  const existing = new Set(options.map(option => option.label.trim().toUpperCase()));
  let n = 1;
  while (existing.has(`OPTION ${n}`)) n++;
  return [...options, { id: id(), label: `Option ${n}` }];
}

export function isDirty(displayName: string, definition: FormDefinition, originalName: string, original: FormDefinition): boolean {
  return displayName !== originalName || JSON.stringify(definition) !== JSON.stringify(original);
}

/** Advisory client validation mirrors domain bounds. HTTP validation/CAS remain authoritative. */
export function validateForm(displayName: string, definition: FormDefinition, publishing = false): FormIssue[] {
  const issues: FormIssue[] = [];
  const issue = (path: string, code: string) => issues.push({ path, code });
  function text(path: string, value: string, limit: number, required: boolean) {
    if (required && !value.trim()) issue(path, "required");
    if (value.length > limit) issue(path, "tooLong");
    if (Array.from(value).some(char => { const n = char.charCodeAt(0); return (n < 32 && n !== 9 && n !== 10 && n !== 13) || (n >= 127 && n <= 159); })) issue(path, "invalidText");
  }
  text("displayName", displayName, LABEL_LIMIT, true);
  text("submitLabel", definition.submitLabel, LABEL_LIMIT, true);
  text("successMessage", definition.successMessage, HELP_LIMIT, true);
  if (publishing && !definition.fields.length) issue("fields", "publishRequiresField");
  if (definition.fields.length > FIELD_LIMIT) issue("fields", "tooMany");
  const fieldIds = new Set<string>();
  const validId = (value: string) => /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value) && value !== "00000000-0000-0000-0000-000000000000";
  definition.fields.forEach((field, i) => {
    const p = `fields[${i}]`;
    const key = field.id.toLowerCase();
    if (!validId(field.id) || fieldIds.has(key)) issue(p + ".id", "invalidOrDuplicateId");
    fieldIds.add(key);
    if (!FIELD_TYPES.some(type => type.kind === field.kind)) issue(p + ".kind", "unsupportedKind");
    text(p + ".label", field.label, LABEL_LIMIT, true);
    text(p + ".helpText", field.helpText, HELP_LIMIT, false);
    if (isChoice(field.kind) && field.options.length === 0) issue(p + ".options", "choiceRequiresOption");
    if (!isChoice(field.kind) && field.options.length) issue(p + ".options", "unexpectedOptions");
    if (field.options.length > OPTION_LIMIT) issue(p + ".options", "tooMany");
    const ids = new Set<string>(), labels = new Set<string>();
    field.options.forEach((option, j) => {
      const o = `${p}.options[${j}]`;
      const id = option.id.toLowerCase(), label = option.label.trim().toUpperCase();
      if (!validId(option.id) || ids.has(id)) issue(o + ".id", "invalidOrDuplicateId");
      ids.add(id);
      text(o + ".label", option.label, LABEL_LIMIT, true);
      if (label && labels.has(label)) issue(o + ".label", "duplicateOptionLabel");
      labels.add(label);
    });
  });
  if (new TextEncoder().encode(JSON.stringify(definition)).length > DEFINITION_BYTE_LIMIT) issue("definition", "tooLarge");
  return issues;
}

export function issueMessage(issue: FormIssue): string {
  const field = /^fields\[(\d+)\]/.exec(issue.path);
  const option = /\.options\[(\d+)\]/.exec(issue.path);
  const label = field ? `Field ${Number(field[1]) + 1}${option ? `, option ${Number(option[1]) + 1}` : ""}`
    : ({ displayName: "Form name", submitLabel: "Submit button", successMessage: "Success message", definition: "Form definition", fields: "Fields" } as Record<string, string>)[issue.path] ?? "Form";
  const messages: Record<string, string> = {
    required: "enter a value.", tooLong: "shorten the text.", invalidText: "remove unsupported control characters.",
    tooMany: "reduce the number of items.", publishRequiresField: "add at least one field before publishing.",
    invalidOrDuplicateId: "a field or option identity is invalid.", unsupportedKind: "this field type is not supported.",
    choiceRequiresOption: "add at least one option.", unexpectedOptions: "this field cannot have options.",
    duplicateOptionLabel: "use unique option labels.", fieldKindChangeRequiresNewId: "replace the field instead of changing its type.",
    tooLarge: "reduce the size of this definition.",
  };
  return `${label}: ${messages[issue.code] ?? "check the value."}`;
}
