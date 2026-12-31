import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { INQIVO_FORM_PICKER_MODAL_ALIAS } from "../constants.js";
import type { PickerContext } from "../api/inqivo-form-picker.js";

export interface FormPickerModalData { context: PickerContext; ownerSignal: AbortSignal; selectedId?: string }
export interface FormPickerModalValue { id: string }
export const INQIVO_FORM_PICKER_MODAL = new UmbModalToken<FormPickerModalData, FormPickerModalValue>(
  INQIVO_FORM_PICKER_MODAL_ALIAS, { modal: { type: "sidebar", size: "small" } });
