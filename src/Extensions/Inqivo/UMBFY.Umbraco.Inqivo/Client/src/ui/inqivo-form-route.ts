const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Both standalone and Hub-hosted sections use these addresses. No storage or visitor data in URLs. */
export function formsBasePath(path = window.location.pathname): string {
  return path.replace(/\/view\/(?:forms(?:\/.*)?|submissions)\/?$/, "/view/forms");
}
export function formLocation(path: string): { root: string; formId: string } | undefined {
  const match = /\/view\/forms\/([^/]+)\/([^/]+)\/?$/.exec(path);
  if (!match || !GUID.test(match[1]) || !GUID.test(match[2])) return undefined;
  return { root: match[1], formId: match[2] };
}
export function formHref(base: string, root: string, formId: string): string {
  if (!GUID.test(root) || !GUID.test(formId)) throw new Error("Invalid form route.");
  return `${base}/${root}/${formId}`;
}
export const FORMS_CHANGED = "umbfy-inqivo-forms-changed";
export function notifyFormsChanged(root: string): void {
  window.dispatchEvent(new CustomEvent(FORMS_CHANGED, { detail: { root } }));
}
