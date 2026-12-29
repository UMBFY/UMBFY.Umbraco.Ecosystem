import { describe, expect, it } from "vitest";
import { FIELD_TYPES, FIELD_LIMIT, OPTION_LIMIT, appendOption, insertField, isDirty, makeField, moveField, shiftField, updateField, validateForm, issueMessage } from "./form-builder.model.js";
import type { FormDefinition, FormField } from "../api/inqivo-forms.js";

const ids = () => {
  let next = 0;
  return () => "00000000-0000-4000-8000-" + (++next).toString().padStart(12, "0");
};
const definition = (fields: FormField[]): FormDefinition => ({ fields, submitLabel: "Send", successMessage: "Thank you" });

describe("Form builder draft model", () => {
  it("creates valid fields for all supported kinds and unique choice identities", () => {
    const id = ids();
    const fields = FIELD_TYPES.map(type => makeField(type.kind, id));
    expect(new Set(fields.map(field => field.id)).size).toBe(11);
    expect(validateForm("Contact", definition(fields))).toEqual([]);
    expect(fields.find(field => field.kind === "select")?.options).toHaveLength(1);
  });
  it("preserves stable identities across drag insertion, keyboard movement and property edits", () => {
    const id = ids(), a = makeField("shortText", id), b = makeField("select", id), c = makeField("email", id);
    const fields = insertField([a, b], c, b.id);
    expect(fields).toEqual([a, c, b]);
    expect(moveField(fields, b.id, a.id)).toEqual([b, a, c]);
    expect(moveField(fields, a.id)).toEqual([c, b, a]);
    expect(shiftField(fields, c.id, -1)).toEqual([c, a, b]);
    const edited = updateField(fields, b.id, { label: "Category", required: true });
    expect(edited[2]).toMatchObject({ id: b.id, kind: "select", options: b.options, label: "Category", required: true });
    expect(b.label).not.toBe("Category");
    expect(moveField(fields, "missing")).toBe(fields);
    expect(insertField(fields, a)).toBe(fields);
  });
  it("caps fields and choices without dropping existing items", () => {
    const id = ids();
    const fields = Array.from({ length: FIELD_LIMIT }, () => makeField("email", id));
    expect(insertField(fields, makeField("date", id))).toBe(fields);
    const options = Array.from({ length: OPTION_LIMIT }, (_, i) => ({ id: id(), label: "Option " + i }));
    expect(appendOption(options, id)).toBe(options);
    expect(appendOption(options.slice(1), id).at(-1)?.label).toBe("Option 100");
  });
  it("requires unique choice labels and at least one field only for publishing", () => {
    expect(validateForm("Blank", definition([]))).toEqual([]);
    expect(validateForm("Blank", definition([]), true)).toContainEqual({ path: "fields", code: "publishRequiresField" });
    const id = ids(), field = makeField("select", id);
    field.options.push({ id: id(), label: " option 1 " });
    const result = validateForm("Contact", definition([field]));
    expect(result).toContainEqual({ path: "fields[0].options[1].label", code: "duplicateOptionLabel" });
    expect(issueMessage(result[0])).toContain("Field 1, option 2");
    expect(validateForm("Contact", definition([{ ...field, label: "", options: [] }]))).toContainEqual({ path: "fields[0].options", code: "choiceRequiresOption" });
  });
  it("detects draft changes separately from publication and detects revert", () => {
    const field = makeField("email", ids()), original = definition([field]);
    expect(isDirty("Contact", definition([{ ...field }]), "Contact", original)).toBe(false);
    expect(isDirty("Contact 2", original, "Contact", original)).toBe(true);
    expect(isDirty("Contact", definition(updateField([field], field.id, { label: "Work email" })), "Contact", original)).toBe(true);
  });
  it("rejects duplicate field IDs, invalid control characters and oversize text", () => {
    const a = makeField("shortText", ids());
    expect(validateForm("Contact", definition([a, { ...a, label: "x".repeat(201), helpText: "\u0000" }]))).toEqual(expect.arrayContaining([
      { path: "fields[1].id", code: "invalidOrDuplicateId" },
      { path: "fields[1].label", code: "tooLong" },
      { path: "fields[1].helpText", code: "invalidText" },
    ]));
  });
});
